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

## Documentação

- [Requisitos e escopo](docs/requirements.md)
- [Arquitetura](docs/architecture.md)
- [Regras confirmadas e pendentes](docs/business-rules.md)
- [Estratégia offline Android](docs/offline-strategy.md)
- [Quests de aprendizagem do módulo de estoque](docs/stock-module-quests.md)

## Limites atuais

A API mantém estoque e histórico separados por setor, pedidos com itens e autoria, e vendas pendentes de validação. Não há pagamentos, contas financeiras, consumo automático da Cozinha, refresh tokens ou sincronização offline nesta etapa. `/health` verifica o processo HTTP, não a conexão ao banco.
