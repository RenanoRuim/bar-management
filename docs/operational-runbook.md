# Runbook operacional

## Inicializacao local

1. Configure `ConnectionStrings:DefaultConnection` com User Secrets.
2. Configure `Authentication:Jwt:SigningKey` com User Secrets.
3. Execute a API.
4. Crie o primeiro Admin pelo comando local.
5. Revise migrations com `dotnet ef migrations list --no-connect`.
6. Gere SQL com `dotnet ef migrations script --idempotent`.

## Migrations

Nunca aplique diretamente em produção antes de:

1. backup aprovado;
2. teste em banco isolado;
3. janela definida;
4. aprovação do responsável;
5. procedimento de rollback/recovery.

Comando local somente em ambiente controlado:

```powershell
dotnet ef database update --project .\backend\src\BarManagement.Infrastructure --startup-project .\backend\src\BarManagement.Api
```

## Health

- `/health/live`: processo HTTP.
- `/health/ready`: dependencia PostgreSQL.
- `/health`: alias de liveness nesta versao.

## Incidentes

### API indisponivel

1. Verificar `/health/live`.
2. Verificar logs e correlation ID.
3. Verificar `/health/ready`.
4. Verificar conexão PostgreSQL sem exibir secrets.
5. Confirmar deployment/memoria/processo.

### Banco indisponivel

1. Nao apagar nem recrear banco.
2. Confirmar prontidao e conectividade.
3. Parar novas escritas se houver risco de corrupcao.
4. Executar restauracao somente pelo procedimento aprovado.
5. Reexecutar migrations pendentes somente apos validacao.

### Token expirado ou suspeita de vazamento

1. Reduzir periodo de expiracao se necessario.
2. Girar a signing key exigira reautenticacao de todos os usuarios.
3. Revogar conta via Identity/disable se o sistema tiver suporte.
4. Investigar logs sem registrar JWT.
5. Comunicar dispositivos compartilhados.

### Falha de migration

1. Preservar banco e log.
2. Identificar migration aplicada pela tabela `__EFMigrationsHistory`.
3. Restaurar backup aprovado se a reversao nao puder ser feita com segurança.
4. Corrigir migration em ambiente isolado.
5. Reexecutar release com aprovação.

## Backup

O procedimento real depende do provedor. Antes de selecionar topologia:

- definir RPO;
- definir RTO;
- criptografia em repouso;
- criptografia em transporte;
- menor privilegio;
- segregacao de acesso;
- retencao;
- restauracao isolada periodica.

Nenhum backup foi criado ou restaurado nesta fase.
