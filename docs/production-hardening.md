# Auditoria de preparação para produção

## Estado

Este documento registra preparação local e auditoria técnica. Ele não declara conformidade nem prontidão para produção.

O ambiente confirmado pelo proprietário é inicialmente:

- API e PostgreSQL na rede local.
- Acesso público não confirmado.
- Até 10 usuários/dispositivos.
- Domínio próprio com HTTPS ainda não confirmado.
- Retenção indefinida informada; responsável por backup ainda será confirmado.

## Evidências técnicas

### Autenticação e autorização

- JWT: `Authentication:Jwt:SigningKey`, issuer, audience e expiração são validados em `Program.cs`.
- Login público existe apenas em `AuthController.Login`.
- `AuthController.GetIdentity`, contas, estoque, pedidos, financeiro, relatórios, cardápio e jornada exigem autenticação.
- Financeiro e relatórios exigem papel `Admin`.
- Mesas, pratos e pedidos mantêm autorização por papel nos controllers.
- A autoria é derivada da claim `sub` no backend; os contratos não devem aceitar `userId` confiável.
- Identidade é limitada por lockout do ASP.NET Core Identity e por rate limiting no login.

Risco aberto: não há revogação imediata de JWT, refresh token ou lista de revogação. O token expira em até 60 minutos por padrão.

### Secrets

- A chave JWT não pode usar menos de 32 bytes.
- Desenvolvimento deve usar User Secrets.
- Fora do desenvolvimento, usar variável/secret de ambiente.
- `.env.example` não contém valor real.
- `appsettings.Development.json` contém apenas CORS de desenvolvimento.
- Testes usam chaves e senhas fictícias.

Não foram encontrados secrets reais no estado atual do repositório por inspeção limitada. O histórico disponível contém padrões de configuração e fixtures, mas não foi verificada criptografia ou valores vazados em outros sistemas.

### HTTP e entrada

- Login tem rate limit por IP: 10 tentativas por 60 segundos.
- Corpo HTTP limitado a 2 MB.
- Timeout padrão de 30 segundos.
- Headers de entrada são JSON e validados pelo ASP.NET Core.
- CORS usa lista explícita em configuração; não há wildcard.
- Respostas internas não devem retornar exceções ao cliente; o handler genérico usa erro interno com correlation ID.
- Health:
  - `/health` e `/health/live`: processo vivo.
  - `/health/ready`: verifica conexão ao banco.

Risco aberto: HTTPS não foi configurado nem validado neste workspace.

### JWT no armazenamento local

- Web mantém o token em memória.
- Mobile usa Expo SecureStore.
- Mobile usa SQLite para catálogo, rascunhos e outbox. SQLite não foi considerado criptografado nesta fase.
- Dispositivos compartilhados continuam um risco operacional mesmo com SecureStore.

### Dependencias

- `dotnet list package --vulnerable --include-transitive`: nenhuma vulnerabilidade reportada.
- Web npm audit: zero vulnerabilidades.
- Mobile npm audit: três vulnerabilidades moderadas em `expo`/`@expo/fingerprint` via `minimatch`.
- Não foi aplicado upgrade major no Expo para evitar quebrar SDK 58.
- Atualizações menores estão disponíveis para Expo e pacotes móveis; não foram instaladas por ausência de aprovação para validação ampla.

### Banco e migrations

A cadeia atual contém:

1. `InitialCreate`
2. `AddStockMovementsAndProductArchive`
3. `AddIdentityAndStockMovementAuthor`
4. `SeparateStockSectorsAndInternalConsumptionReview`
5. `AddDiningOrdersAndSales`
6. `AddFinanceModule`
7. `AddDailyMenus`
8. `AddWorkHours`

Não foi possível determinar quais migrations estão aplicadas porque a auditoria foi executada sem conexão ao banco. Nenhuma migration foi aplicada nesta fase.

## Riscos

| Severidade | Risco | Evidencia | Estado |
|---|---|---|---|
| Critica | HTTPS externo nao validado | API nao usa redirecionamento HTTPS explicito | Aberto |
| Critica | Nao existe restauracao validada | Nenhum backup/restauracao isolada executada | Aberto |
| Alta | JWT nao possui revogacao imediata | JWT Bearer expirando em 60 min por padrao | Aceito nesta fase |
| Alta | Dados locais mobile nao sao criptografados | SQLite + SecureStore apenas para token | Aberto |
| Media | Lockout/rate limit nao substituem WAF/controle de rede | Middleware local apenas | Aceito inicialmente |
| Media | Vulnerabilidades moderadas no toolchain Expo | Auditoria npm mobile | Risco monitorado |
| Media | Retencao indefinida de dados | Nao existe purga automatica | Decisao pendente |

## Coisas nao verificadas

- HTTPS externo real e certificados.
- Publicacao DNS e proxy reverso.
- Restauração real de PostgreSQL.
- Backup, criptografia de backup e menor privilégio por provedor.
- Resistencia a carga e penetracao.
- Funcionamento da fila offline em rede instavel real.
- MFA, SSO ou revogacao centralizada.
