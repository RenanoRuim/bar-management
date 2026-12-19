# Bar Management V2

Base didática para um sistema de gerenciamento de pequeno bar/restaurante. Inclui estoque separado do Bar e da Cozinha, autenticação e fluxo de mesas, pedidos e fechamentos sujeitos à validação do Admin.

## Stack

- Backend: C#, .NET 10 LTS, ASP.NET Core Web API, Entity Framework Core e PostgreSQL/Npgsql.
- Mobile: React Native, Expo, TypeScript e Expo Router.
- Web: React, TypeScript e Vite.
- Testes do backend: xUnit.

## Estrutura

```text
backend/
  BarManagement.sln
  src/
    BarManagement.Api/             # HTTP, Controllers e composição
    BarManagement.Application/    # Serviços e contratos
    BarManagement.Domain/         # Entidades e regras
    BarManagement.Infrastructure/ # EF Core e PostgreSQL
  tests/BarManagement.Tests/
frontend/
  mobile/
  web/
docs/
  architecture.md
  business-rules.md
  offline-strategy.md
  requirements.md
  stock-module-quests.md
```

Consulte [Quests do módulo de estoque](docs/stock-module-quests.md) para a sequência de aprendizagem, migration e exercícios pendentes.

## Pré-requisitos e banco

Instale .NET 10 SDK e Node.js compatível com Expo. PostgreSQL deve estar instalado e iniciado para os endpoints de produtos. Configure a connection string sem gravar credenciais no código:

```powershell
dotnet user-secrets set --project .\backend\src\BarManagement.Api "ConnectionStrings:DefaultConnection" "Host=localhost;Port=5432;Database=bar_management;Username=SEU_USUARIO;Password=SUA_SENHA"
```

Configure também uma chave aleatória para assinar os JWTs. Ela deve ter pelo menos 32 bytes; gere uma chave nova e mantenha-a somente nos User Secrets em desenvolvimento:

```powershell
$rng = [Security.Cryptography.RandomNumberGenerator]::Create()
$bytes = New-Object byte[] 48
$rng.GetBytes($bytes)
$jwtKey = [Convert]::ToBase64String($bytes)
dotnet user-secrets set --project .\backend\src\BarManagement.Api "Authentication:Jwt:SigningKey" $jwtKey
$rng.Dispose()
Remove-Variable jwtKey, bytes, rng
```

Fora do desenvolvimento, injete `Authentication__Jwt__SigningKey` pelo gerenciador de secrets/variáveis de ambiente do ambiente de execução. Não grave a chave em `appsettings`, `.env`, código ou repositório. `Authentication:Jwt:Issuer` e `Audience` têm valores de aplicação padrão; `ExpirationMinutes` é 60 (permitido de 1 a 1440).

O arquivo `backend/.env.example` lista nomes de configuração, mas o ASP.NET Core não carrega `.env` automaticamente. As migrations existentes criam produtos e histórico; `AddIdentityAndStockMovementAuthor` adiciona as tabelas do Identity e autoria nullable. `SeparateStockSectorsAndInternalConsumptionReview` adiciona os setores e revisão sem apagar histórico. `AddDiningOrdersAndSales` cria tabelas novas para mesas, catálogo de pratos, pedidos, alterações auditáveis de itens e vendas. Ela não altera nem recria os produtos ou movimentos existentes. Revise e aplique as migrations no banco apropriado; não execute em produção sem o processo de backup/aprovação do ambiente:

```powershell
dotnet ef database update --project .\backend\src\BarManagement.Infrastructure --startup-project .\backend\src\BarManagement.Api
```

Com o PostgreSQL configurado e as migrations aplicadas, crie o primeiro administrador pelo comando local. Ele solicita o e-mail e lê a senha sem exibi-la; não há senha padrão e o comando recusa criar um segundo administrador inicial:

```powershell
dotnet run --project .\backend\src\BarManagement.Api -- create-admin
```

O comando cria os papéis `Admin` e `Funcionário`. Depois disso, entre pela tela de login; um Admin pode criar contas de funcionários em `POST /api/accounts/employees`. O token expira após 60 minutos por padrão; nesta etapa não há refresh token, então é necessário entrar novamente quando expirar.

## Executar

Execute os comandos da raiz em terminais separados. A API e o PostgreSQL precisam estar ligados para o web/mobile carregar e alterar produtos.

```powershell
# API e Swagger em http://localhost:5080/swagger
dotnet run --project .\backend\src\BarManagement.Api -- --urls http://localhost:5080
```

```powershell
# Testes (usa SQLite temporário; não exige PostgreSQL)
dotnet test .\backend\BarManagement.sln
```

```powershell
# Mobile
cd .\frontend\mobile
npm run start
```

```powershell
# Painel web
cd .\frontend\web
npm run dev
```

Para validar os frontends:

```powershell
cd .\frontend\web
npm run build
npm run lint
cd ..\mobile
npx tsc --noEmit
npm run lint
```

O painel web fica normalmente em `http://localhost:5173` e encaminha as chamadas `/api` para a API na porta 5080. O Expo inicia o app mobile; use o QR code para abrir no Expo Go.

Para usar o app em um aparelho físico, o computador e o telefone precisam estar na mesma rede. Crie `frontend/mobile/.env.local` com o endereço IPv4 do computador:

```text
EXPO_PUBLIC_API_URL=http://192.168.1.25:5080/api
```

Troque `192.168.1.25` pelo endereço local do seu computador. Inicie a API acessível pela rede com:

```powershell
dotnet run --project .\backend\src\BarManagement.Api -- --urls http://0.0.0.0:5080
```

Se o Windows Firewall perguntar, permita o acesso na rede privada. Em emuladores Android, use `http://10.0.2.2:5080/api` como `EXPO_PUBLIC_API_URL`; `localhost` no celular/emulador aponta para o próprio dispositivo.

O painel web e o app mobile exibem login e permitem alternar entre Bar e Cozinha. Cada setor tem produtos, saldos e histórico separados. Produtos da Cozinha não precisam de preço ou categoria comercial; produtos do Bar mantêm os campos obrigatórios existentes. Ambos os papéis autenticados podem consultar mesas, abrir e alterar pedidos e fechar contas. Apenas Admin administra mesas e pratos, consulta fechamentos pendentes e valida/devolve vendas. A API aplica as permissões; a interface não é uma barreira de segurança. O web mantém o token somente em memória; o mobile usa Expo SecureStore. Nenhum cliente envia o ID do usuário nos comandos: a API deriva o autor das claims do token validado. `/health` continua público.

Rotas de estoque:

- `GET /api/stock/Bar/products` e `GET /api/stock/Cozinha/products`: consulta autenticada, isolada por setor.
- `POST /api/stock/{setor}/products`, `PUT/DELETE /api/stock/{setor}/products/{id}`: apenas Admin; cozinha aceita `salePrice` e `type` ausentes.
- `GET /api/stock/{setor}/products/{id}/movements`: histórico do produto daquele setor.
- `POST .../entries`: apenas Admin. `POST .../withdrawals`: Admin ou Funcionário, com `operationId`, quantidade inteira positiva e `reason` (`Venda`, `ConsumoInterno` ou `Perda`).
- `GET /api/stock/{setor}/internal-consumption/reviews` e `POST .../reviews/{reviewId}`: apenas Admin. A decisão exige motivo e não altera o saldo. `GET .../reviews/rejected` lista saídas rejeitadas que podem precisar de ajuste.
- `POST /api/stock/{setor}/products/{id}/adjustments`: apenas Admin; ajuste compensatório exige delta inteiro assinado diferente de zero, justificativa e operação idempotente. Pode corrigir uma saída de ConsumoInterno rejeitada ou uma retirada Venda, incluindo a baixa feita por um item de pedido.

Saídas de venda e consumo interno baixam o saldo imediatamente. Consumo interno cria pendência de revisão na mesma transação; aprovar/rejeitar mantém a saída no histórico. Correções são movimentos compensatórios explícitos, nunca exclusões ou reposições silenciosas. A retirada manual com motivo “Venda” permanece disponível para movimentos não originados por pedido. Pedidos de produtos do Bar baixam o estoque uma única vez ao adicionar o item; pratos não baixam automaticamente estoque da Cozinha.

## Mesas, pedidos e fechamentos

Funcionários e Admin podem anotar pedidos em mesas, adicionar produtos do Bar e pratos do catálogo, reduzir quantidades com motivo e fechar contas. Admin cadastra as mesas e o catálogo de pratos. O catálogo de pratos não tem vínculo com produtos ou insumos da Cozinha. O preço/nome aplicado fica congelado no item; subtotais e total são calculados pela API.

Adicionar produto do Bar grava a retirada `Venda` e o item na mesma transação. Cada tentativa do cliente usa `operationId`; um retry deve reutilizar exatamente o mesmo UUID para não debitar duas vezes. Falta de saldo retorna HTTP 409 e não grava item nem movimento. Pratos não baixam estoque da Cozinha. Redução de item registra evento com autoria e não repõe estoque. Se necessário, Admin registra um ajuste compensatório explícito ligado ao movimento de venda; não se apagam itens nem movimentos.

Todo fechamento, inclusive feito por Admin, cria uma venda `Pendente`. Só Admin pode consultar pendências e validar ou devolver para correção com justificativa. Devolução reabre o mesmo pedido; a venda anterior continua no histórico e o próximo fechamento cria outra venda pendente. Não há pagamentos ou financeiro nesta etapa.

Rotas principais:

- `GET /api/tables`; `POST /api/tables`; `DELETE /api/tables/{tableId}` (Admin administra mesas; uma mesa com pedido aberto não pode ser inativada).
- `GET /api/tables/{tableId}/orders`; `POST /api/tables/{tableId}/orders` (ambos os papéis).
- `GET /api/orders/{orderId}`; `POST /api/orders/{orderId}/items`; `POST /api/orders/{orderId}/items/{itemId}/reductions`; `POST /api/orders/{orderId}/close`.
- `GET /api/menu/dishes` (autenticado); `POST /api/menu/dishes`; `PUT/DELETE /api/menu/dishes/{dishId}` (Admin).
- `GET /api/sales/pending`; `POST /api/sales/{saleId}/validate`; `POST /api/sales/{saleId}/return` (Admin).

## Financeiro

Somente Admin acessa o módulo financeiro. Valores usam BRL com `decimal` e PostgreSQL `numeric(12,2)`, com arredondamento Half-Up em duas casas. Contas a pagar e receber têm estados `Pendente`, `Parcial`, `Pago`, `Vencido` e `Cancelado`.

- A validação de uma venda cria automaticamente uma conta a receber pendente vinculada à venda. Venda pendente não gera receita confirmada.
- Recebimentos podem ser parciais e divididos entre `Dinheiro`, `PIX`, `CartaoDebito` e `CartaoCredito`. Não há parcelamento automático nesta fase.
- A competência separa a data da venda/despesa da data efetiva dos pagamentos. Não há abertura/fechamento de caixa diário.
- Contas a pagar exigem categoria de despesa, descrição, valor, competência, vencimento e fornecedor opcional. Categorias iniciais são gerenciadas pelo Admin.
- Ajustes de valor, cancelamentos e estornos são auditáveis e append-only; registros originais não são apagados.
- Não há dashboard financeiro nem cálculo de lucro contábil nesta fase. O painel mostra totais por lançamento e pagamentos confirmados.

Rotas financeiras:

- `GET/POST /api/finance/categories`; `PUT/DELETE /api/finance/categories/{id}`: categorias e classificação.
- `GET /api/finance/entries?kind=Receber|Pagar&status=...`; `GET /api/finance/entries/{id}`.
- `POST /api/finance/payables`: cria conta a pagar.
- `POST /api/finance/entries/{id}/adjustments`: ajuste auditável de valor.
- `POST /api/finance/entries/{id}/cancel`: cancela sem remover histórico.
- `POST /api/finance/entries/{id}/payments`: registra recebimento/pagamento parcial ou integral com `operationId`.
- `POST /api/finance/payments/{id}/estornar`: estorna pagamento preservando o registro original.

## Relatórios financeiros

Somente Admin acessa `GET /api/reports/finance/dashboard?start={ISO UTC}&end={ISO UTC}`. O intervalo é obrigatório, usa limites `[start, end)` e permite no máximo 366 dias. O período padrão no web é o mês atual UTC.

- `validatedSales`: vendas com `SaleStatus.Validada`, somadas pela data `ReviewedAtUtc`.
- `pendingSales`: vendas com `SaleStatus.Pendente`, somadas pela data `CreatedAtUtc`; são exibidas separadamente e não entram em receita confirmada.
- `returnedSales`: vendas devolvidas pela data `ReviewedAtUtc`, excluídas da receita confirmada.
- `competenceReceipts`: lançamentos `Receber` não cancelados somados por `CompetenceDateUtc`, incluindo ajustes; não considera pagamentos.
- `competencePayments`: lançamentos `Pagar` não cancelados somados por `CompetenceDateUtc`, incluindo ajustes.
- `cashInflows` e `cashOutflows`: pagamentos confirmados com `PaidAtUtc` no período, vinculados a lançamentos `Receber` ou `Pagar`; pagamentos estornados são excluídos.
- `overdueReceivables` e `overduePayables`: saldo ajustado não pago cujo `DueDateUtc` é anterior à data atual UTC.
- `receivablesOutstanding` e `payablesOutstanding`: saldos ajustados menos pagamentos confirmados em todos os lançamentos abertos.
- Agrupamentos por categoria de lançamento e por forma de pagamento. Não há agrupamento por funcionário/setor porque os dados financeiros não sustentam essa classificação.
- Comparação usa o período imediatamente anterior com a mesma duração.

Não há métrica de lucro nesta fase. Não existem custo de aquisição, folha, impostos ou critérios contábeis completos para isso. O dashboard não altera registros e não exige migration.

## Registro de horas trabalhadas

Funcionários podem iniciar/encerrar turnos próprios e registrar múltiplos intervalos no turno. Intervalos precisam ser encerrados antes da saída. Uma entrada não é permitida enquanto já existe turno aberto para o usuário.

- Instantes são persistidos em UTC e apresentados no fuso `America/Sao_Paulo`.
- Múltiplos turnos por dia são permitidos.
- Funcionário consulta somente os próprios registros.
- Admin consulta registros da equipe e corrige entrada/saída de turno ou intervalo com justificativa.
- Correções são append-only e registram valor anterior, novo valor, autor e `operationId`.
- Não há fechamento/aprovação de período, folha de pagamento, cálculo oficial de horas extras, benefícios, impostos ou descontos nesta fase.
- Totais simples são duração bruta, tempo de intervalos e duração líquida; não são horas extras legais.
- Retenção indefinida e sem exclusão física.

Rotas:

- `GET /api/work-hours/me/open`
- `GET /api/work-hours/me?start=ISO&end=ISO`
- `POST /api/work-hours/me/shift/start|end`
- `POST /api/work-hours/me/interval/start|end`
- `GET /api/work-hours/team?employeeUserId=&start=&end=` — Admin
- `POST /api/work-hours/shifts/{shiftId}/corrections` — Admin

## Cardápio diário

O catálogo comercial existente em `menu_dishes` continua sendo a única fonte de pratos. A Fase 6 adiciona cardápios por data sem duplicar o catálogo.

- O dia é calculado no fuso `America/Sao_Paulo`. O formato da data é `yyyy-MM-dd`.
- Há no máximo um cardápio por data. Estados: `Rascunho` e `Publicado`.
- Admin cria, copia, salva e publica. Publicado não pode ser editado diretamente.
- Cópia do dia anterior cria um novo rascunho para a data destino.
- Cada item publicado guarda nome e preço congelados no momento da montagem/publicação. Alterações posteriores no catálogo ou em outro cardápio não alteram os itens publicados nem pedidos antigos.
- Pratos podem ser ordenados e marcados disponíveis/indisponíveis. A disponibilidade pode ser alterada por Admin ou Funcionário.
- Quando existe um cardápio publicado na data local, somente pratos listados e disponíveis podem ser adicionados a pedidos. Quando não existe cardápio publicado, o catálogo permanece como fallback.
- A divulgação desta fase é interna e autenticada no painel web e no app; não há página pública, PDF, imagem ou link público.
- Pratos continuam sem vínculo com insumos ou movimentos da Cozinha.

Rotas:

- `GET /api/daily-menus/today`
- `GET /api/daily-menus/{yyyy-MM-dd}`
- `GET /api/daily-menus?take=30`
- `PUT /api/daily-menus/{yyyy-MM-dd}` — Admin
- `POST /api/daily-menus/{yyyy-MM-dd}/publish` — Admin
- `POST /api/daily-menus/copy` — Admin
- `PUT /api/daily-menus/{yyyy-MM-dd}/items/{dishId}/availability` — Admin ou Funcionário

## Documentação

- [Requisitos e escopo](docs/requirements.md)
- [Arquitetura](docs/architecture.md)
- [Regras confirmadas e pendentes](docs/business-rules.md)
- [Estratégia offline Android](docs/offline-strategy.md)
- [Quests de aprendizagem do módulo de estoque](docs/stock-module-quests.md)
- [Auditoria de preparação para produção](docs/production-hardening.md)
- [Checklist pré-release](docs/pre-release-checklist.md)
- [Runbook operacional](docs/operational-runbook.md)

## Limites atuais

A API mantém estoque e histórico separados por setor, pedidos com itens e autoria, vendas pendentes de validação e financeiro mínimo. Não há caixa diário, lucro contábil, relatórios avançados, parcelamento automático, consumo automático da Cozinha ou refresh tokens nesta etapa. O Android possui cache e outbox limitados conforme a seção de suporte offline.

## Preparação para uso real

A Fase 9 é uma auditoria local, não uma publicação automática. `/health/live` verifica o processo e `/health/ready` verifica o PostgreSQL. Login possui rate limit, o corpo HTTP tem limite e timeout, e respostas internas usam problem details sem detalhe de exceção.

HTTPS externo, provedor, DNS, backup, restauração real, domínio, RPO/RTO e acesso operacional ainda não foram validados ou definidos. Consultar [Auditoria de preparação para produção](docs/production-hardening.md), [Checklist pré-release](docs/pre-release-checklist.md) e [Runbook operacional](docs/operational-runbook.md) antes de expor o sistema à internet.
