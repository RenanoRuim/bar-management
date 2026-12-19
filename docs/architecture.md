# Arquitetura

## Escolha

O backend é um monólito modular numa única solução .NET, separado em camadas. A API e o PostgreSQL são centrais; mobile e web são clientes HTTP. A solução evita microservices, CQRS, Mediator e barramentos, mantendo um fluxo direto para aprender.

Os nomes de classes existentes seguem o padrão em inglês do scaffold .NET; a documentação e as regras estão em português. Os nomes de tabelas/colunas são explícitos no mapeamento e não dependem dos nomes C#.

## Projetos

- **BarManagement.Api**: Controllers, contratos JSON, validação HTTP, rotas, Swagger, tratamento de erros e composição da aplicação.
- **BarManagement.Application**: serviços de casos de uso e interfaces de repositório, sem dependência do EF Core.
- **BarManagement.Domain**: `Product`, `StockMovement`, `InternalConsumptionReview`, `RestaurantTable`, `DiningOrder`, `OrderItem`, `OrderItemAdjustment`, `MenuDish`, `Sale`, setores, estados e regras que não devem ser violadas.
- O financeiro usa `FinancialCategory`, `FinancialEntry`, `FinancialEntryAdjustment` e `FinancialPayment`. Não compartilha entidades ou movimentos com estoque.
- **BarManagement.Infrastructure**: DbContext, mapeamento PostgreSQL, migrations e implementação de repositórios com EF Core/Npgsql.
- **BarManagement.Tests**: testes xUnit de domínio e HTTP. Os testes automatizados normais não dependem de um PostgreSQL em execução.

Dependências permitidas: Domain não depende de outras camadas; Application depende de Domain; Infrastructure implementa os contratos da Application e depende de Domain; Api conecta as camadas. Controllers dependem da Application, não acessam o DbContext diretamente.

## Autenticação e autorização

O ASP.NET Core Identity usa chaves `Guid` e as tabelas PostgreSQL `AspNetUsers`, `AspNetRoles` e tabelas auxiliares no `BarManagementDbContext` existente. O login em `POST /api/auth/login` emite JWT Bearer assinado, com expiração finita configurável (60 minutos por padrão); não há refresh token nesta etapa e o usuário precisa autenticar novamente ao expirar. `GET /api/auth/me` retorna a identidade e os papéis validados.

Não há cadastro público. O comando local `dotnet run --project .\\backend\\src\\BarManagement.Api -- create-admin` cria apenas o primeiro administrador, solicita senha sem eco no terminal e falha caso já exista um Admin. Os papéis são `Admin` e `Funcionário`; `POST /api/accounts/employees` só permite Admin e sempre atribui o papel Funcionário, sem aceitar papel pelo JSON.

Produtos, histórico e demais controllers de API exigem autenticação. Ambos os papéis podem consultar Bar/Cozinha e registrar retiradas com motivo. Apenas Admin pode criar/editar/inativar produtos, registrar entradas, revisar consumo interno, administrar mesas e pratos, e validar/devolver fechamentos. Funcionário e Admin podem criar pedidos, alterar itens de pedidos abertos e fechar contas. Ajustes compensatórios exigem Admin. Somente login e `/health` permanecem públicos. As permissões são verificadas na API, não somente nas telas.

Configure `Authentication:Jwt:SigningKey` com User Secrets em desenvolvimento e `Authentication__Jwt__SigningKey` por secret/variável de ambiente fora dele. A chave deve ter ao menos 32 bytes e não deve ser versionada. O web mantém o JWT em memória; o mobile usa Expo SecureStore.

## Fluxo HTTP

Para cadastrar um produto:

1. `POST /api/products` chega a `ProductsController`.
2. ASP.NET valida o `CreateProductRequest`.
3. `ProductService` cria `Product`; o Domain valida os invariantes.
4. `ProductRepository` grava o produto e o saldo inicial, atribuindo o ID do usuário validado no token, no mesmo `SaveChanges`.
5. O Controller devolve HTTP 201 com o recurso criado.

Para retirar estoque:

1. `POST /api/stock/{setor}/products/{id}/withdrawals` recebe `operationId`, quantidade positiva e motivo.
2. O serviço valida o comando.
3. A Infrastructure atualiza o saldo com uma condição atômica no PostgreSQL.
4. Se a atualização funcionar, grava o movimento com o saldo resultante, na mesma transação.
5. O endpoint devolve o movimento. Se não houver saldo suficiente, devolve HTTP 409 e a quantidade disponível.

`GET /api/stock/{Bar|Cozinha}/products` e `GET /api/stock/{setor}/products/{id}/movements` mantêm consultas separadas por setor. Os endpoints de cadastro/edição usam a mesma entidade e regras compartilhadas; os campos comerciais permanecem obrigatórios no Bar e opcionais na Cozinha. As rotas legadas `/api/products` continuam apontando para Bar.

Retiradas `ConsumoInterno` criam a pendência de revisão na mesma transação que atualiza o saldo e grava o movimento. `GET /api/stock/{setor}/internal-consumption/reviews` lista pendências para Admin; o endpoint de decisão grava status, motivo, revisor e instante sem alterar estoque. Rejeição não desfaz a baixa. O ajuste posterior é um movimento assinado separado, autorizado apenas para Admin e vinculado à saída rejeitada; uma retirada `Venda` de pedido também pode ser compensada explicitamente após correção de item. Cada ajuste usa nova operação idempotente. Nunca se apaga histórico.

`Venda` também pode continuar sendo usada como motivo de retirada manual. No fluxo de pedido, `POST /api/orders/{orderId}/items` valida que o pedido está aberto e, para produto do Bar, debita estoque e grava movimento e item na mesma transação. O `operationId` do item é compartilhado com o movimento e protegido por índices únicos; repetir a solicitação com a mesma chave e os mesmos dados devolve o item existente. Reutilizar a chave com dados divergentes resulta em HTTP 409. Pratos têm catálogo comercial próprio (`menu_dishes`) e não estão ligados ao estoque da Cozinha.

O preço e o nome são copiados para cada `order_item` ao adicionar o item; alterações posteriores no cadastro não mudam o pedido. O total é calculado no backend com os preços congelados e os eventos de redução. `order_item_adjustments` é append-only: cada redução guarda delta negativo, motivo, instante e usuário. Reduzir/remover um item não repõe estoque automaticamente. Se a reposição for necessária, Admin registra movimento compensatório explícito ligado à retirada `Venda`; não se elimina o item nem a retirada original.

Fechar um pedido aberto grava o instante/autor, impede alterações normais subsequentes e cria uma `Sale` pendente mesmo quando quem fecha é Admin. Apenas Admin revisa a venda com motivo. A validação mantém o pedido fechado; a devolução muda a venda para `Devolvida` e reabre o mesmo pedido na mesma transação. A venda e o fechamento anteriores ficam preservados; o próximo fechamento cria outra linha `sales`. Não há pagamentos ou financeiro nesta etapa.

## Concorrência do estoque

Uma leitura seguida de gravação simples é insegura: dois clientes podem ler 1, ambos calcular 0 e a segunda gravação sobrescrever a primeira sem perceber. Por isso, retirar estoque não é um `PUT` de quantidade.

O PostgreSQL executa uma única atualização equivalente a:

```sql
UPDATE products
SET quantity = quantity - @quantidade
WHERE id = @id AND is_active = TRUE AND quantity >= @quantidade;
```

O resultado informa quantas linhas foram alteradas. Para duas retiradas de uma unidade quando há somente uma:

- Uma atualização altera a linha e o saldo passa a zero.
- A outra espera pela trava de linha do PostgreSQL; ao continuar, a condição é reavaliada e nenhuma linha é alterada.
- A segunda operação recebe HTTP 409 (`Estoque insuficiente`); nunca grava saldo negativo.

Um check constraint no banco (`quantity >= 0`) é uma segunda barreira contra dados inválidos, inclusive se outra parte do programa tentar gravar incorretamente.

O movimento e o novo saldo são gravados na mesma transação. Se salvar o histórico falhar, o saldo também volta; não há saldo alterado sem seu movimento registrado.

Cada comando exige um `operationId` UUID do cliente. Um índice único o torna uma chave de idempotência: repetir o mesmo comando não debita duas vezes e devolve o resultado já registrado; reutilizar o mesmo UUID para outro produto/tipo/quantidade devolve conflito. Isso também prepara o protocolo para retries de rede e futura sincronização offline, sem implementar fila offline.

## Histórico e exclusão

`products.sector` atribui cada produto ao Bar ou à Cozinha; todas as leituras e mutações filtram pelo setor, então uma operação em um item não altera o outro. `stock_movements` guarda saldo inicial, entradas, retiradas e ajustes compensatórios assinados, quantidade/saldo resultante, horário UTC, `operation_id`, motivo, vínculo/justificativa de compensação e autor opcional. Novos movimentos HTTP recebem o autor das claims do JWT validado; nunca se aceita o ID do usuário no JSON. A revisão única por saída fica em `internal_consumption_reviews`. A migration de separação usa default/backfill Bar nos produtos existentes, mantém campos comerciais atuais sem alterações nos produtos antigos e permite reason null nos movimentos históricos; não os apaga.

As tabelas de pedidos são aditivas: `restaurant_tables`, `dining_orders`, `menu_dishes`, `order_items`, `order_item_adjustments` e `sales`, com FKs restritivas para não apagar o histórico. `order_items` aponta a exatamente uma origem (produto do Bar com movimento associado, ou prato sem movimento); `sales` guarda total congelado e autor/revisor. Todos os autores e revisores de operações são IDs derivados do JWT; os clientes não enviam userId.

Na Fase 4, todos os endpoints em `FinanceController` exigem papel `Admin`. A integração ocorre somente quando `Sale.Review` valida uma venda: dentro da mesma transação, o sistema cria uma `FinancialEntry` do tipo `Receber`, vinculada ao `saleId`, com valor congelado da venda e vencimento na data de validação. `FinancialEntry` tem lançamento original, ajustes assinados, pagamentos confirmados/estornados, cancelamento auditável e recalcula estados no backend. Não existem dashboards ou lucro contábil.

Na Fase 5, `FinanceReportsController` expõe somente leitura em `/api/reports/finance/dashboard`, protegido por papel `Admin`. `FinanceReportService` valida o período UTC de até 366 dias; `FinanceReportRepository` agrega vendas, lançamentos, ajustes e pagamentos no backend. O endpoint não altera registros financeiros. Pendências e devoluções são separadas; pagamentos estornados não entram no caixa realizado. Não há métrica de lucro porque não existem custos suficientes no modelo.

Na Fase 6, `DailyMenu` e `DailyMenuItem` adicionam uma seleção diária sobre o catálogo `MenuDish` existente. `daily_menus.menu_date` é único e usa o dia local confirmado em `America/Sao_Paulo`. `DailyMenuStatus` separa `Rascunho` e `Publicado`. Itens publicados congelam nome e preço e não são ligados a estoque da Cozinha. `DailyMenusController` exige autenticação; edição/publicação exige Admin e alteração de disponibilidade permite Admin/Funcionário. Ao adicionar prato ao pedido, `OrderRepository` verifica o cardápio publicado da data local: item ausente ou indisponível é rejeitado; sem cardápio publicado preserva o fallback do catálogo atual.

Na Fase 7, `WorkShift`, `WorkInterval` e `WorkShiftCorrection` registram jornada sem misturar estoque, vendas ou financeiro. O funcionário é derivado da claim `sub` do JWT; cliente não envia autoria. `WorkShift` possui operação única de entrada e opcional operação de saída; intervalos seguem o mesmo padrão. Admin corrige o turno ou um intervalo criando registro `work_shift_corrections` append-only. O sistema impede turno aberto duplicado e intervalo aberto duplicado. Instantes são UTC e a apresentação usa `America/Sao_Paulo`. Não há fechamento de período nem cálculo salarial/legal.

Pagamentos usam `operationId` único, transações EF e saldo restante calculado no servidor. Um pagamento parcial atualiza o lançamento para `Parcial`; pagamentos que atingem o ajuste do lançamento atualizam para `Pago`. Estorno marca o pagamento como `Estornado`, preserva o valor/autor/instante e recalcula o lançamento. Cancelamento exige justificativa e não apaga registros; lançamento com pagamento confirmado não pode ser cancelado até que os pagamentos sejam estornados.

Excluir um produto significa inativá-lo (`is_active = false`). Produtos inativos somem das consultas e não aceitam novos movimentos, mas permanecem no banco para preservar o histórico. Não existe restauração na API atual.

## Injeção de dependência e erros

`Program.cs` registra Controllers, serviços de aplicação, Identity, autenticação JWT Bearer, autorização, Problem Details, Swagger e health check. `AddInfrastructure` registra DbContext e repositórios. A conexão vem de `ConnectionStrings:DefaultConnection`, configurada localmente com User Secrets.

Erros de validação HTTP retornam 400, recurso inexistente retorna 404, saldo insuficiente e conflito de idempotência retornam 409. `AddProblemDetails` e `UseExceptionHandler` tratam exceções não previstas. `/health` verifica o processo HTTP; não verifica o banco.

## Persistência e migrations

O EF Core mapeia produtos, movimentos, revisões, Identity, pedidos e financeiro; Npgsql é o provedor. `InitialCreate` cria produtos, `AddStockMovementsAndProductArchive` adiciona o estado ativo e histórico, `AddIdentityAndStockMovementAuthor` adiciona Identity e autor nullable, `SeparateStockSectorsAndInternalConsumptionReview` aplica a separação, motivo, revisão e compensação, `AddDiningOrdersAndSales` cria as tabelas de pedidos e vendas, e `AddFinanceModule` cria categorias, lançamentos, ajustes e pagamentos aditivamente. O usuário deve revisar e aplicar migrations; não presumir que já foram aplicadas nem executá-las em produção sem processo aprovado.

O preço está como PostgreSQL `numeric` sem moeda, escala ou precisão máxima definidas. Decida essas regras antes de congelar o esquema de produção. User Secrets armazenam credenciais locais; `.env.example` é apenas referência, pois ASP.NET Core não carrega `.env` automaticamente.

## Preparação operacional

A API inicializa health liveness e readiness separadamente. `/health` e `/health/live` representam disponibilidade do processo; `/health/ready` verifica PostgreSQL sem revelar detalhes ao cliente. Requisições recebem correlation ID em `X-Correlation-Id` e logs estruturados registram método, caminho e status sem body, senha ou JWT.

Login possui rate limiting por IP e o Identity possui lockout. Corpos HTTP são limitados e timeout padrão é aplicado pela API. CORS é explícito por ambiente; não há wildcard configurado. Uma implantação pública requer HTTPS/TLS, proxy reverso e configuração operacional que ainda não foi decidida.

O estado atual não inclui revogação imediata de JWT nem refresh token. A chave JWT e a connection string devem vir de User Secrets/secret manager/variáveis de ambiente. Nenhuma migration deve ser aplicada em produção sem backup, banco isolado, aprovação e procedimento de recuperação.

## Frontends

Expo e React/Vite conversam com a API HTTP; nenhum frontend conecta diretamente ao PostgreSQL. Os clientes devem enviar `operationId` estável em cada tentativa de movimento/adição de item e reutilizar o mesmo UUID ao tentar novamente a mesma operação. Uma operação nova precisa de outro UUID. O mobile inclui fluxo de mesas, catálogo e pedidos; o web permite Admin consultar e revisar vendas pendentes. O painel web não terá modo offline. A fila persistente e sincronização do Android continuam futuras.

Na Fase 8 o Android usa `expo-sqlite` para catálogo e uma outbox local. O cache guarda última leitura de produtos/pratos com timestamp. Rascunho de pedido fica somente no SQLite e não usa endpoint nem baixa estoque. Entrada/saída de jornada usa UUID persistente e sincronizacao com o servidor. O servidor continua autoritativo e deriva autor do JWT. Logout fica bloqueado enquanto houver itens pendentes ou em atencao do usuario. Estoque, consumo interno e fechamento continuam online-only. Esta fase nao cria migration no servidor.

## Testes

Testes unitários verificam validações e mudanças no Domain. `WebApplicationFactory<Program>` usa SQLite temporário para validar login, 401/403, papéis, criação de funcionário, autoria e fluxos de pedido/venda. Os testes cobrem retry idempotente, falta de saldo, congelamento de preços, ausência de baixa para pratos, redução sem reposição, compensação explícita e devolução que reabre o mesmo pedido sem apagar histórico. O teste de concorrência real do estoque deve usar PostgreSQL: duas retiradas simultâneas da última unidade devem resultar em um sucesso, uma 409 e saldo final zero.
