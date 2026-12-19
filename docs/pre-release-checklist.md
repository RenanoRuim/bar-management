# Checklist pre-release

## Antes de qualquer publicacao

- [ ] Confirmar provedor, servidor, PostgreSQL, região e orçamento.
- [ ] Confirmar LAN inicial ou acesso pela internet.
- [ ] Confirmar domínio, DNS e HTTPS.
- [ ] Confirmar responsável por backup e restauração.
- [ ] Definir RPO e RTO.
- [ ] Confirmar limite de usuários/dispositivos.
- [ ] Confirmar política de retenção e exclusão.
- [ ] Definir responsáveis por host, banco, logs e backups.
- [ ] Definir usuário PostgreSQL de menor privilégio.
- [ ] Confirmar não haver secrets reais em configuração ou bundle.
- [ ] Confirmar que Admin inicial existe e primeiro funcionário foi criado.
- [ ] Confirmar migrations pendentes sem aplicar em produção.
- [ ] Executar backup antes das migrations.
- [ ] Executar migration em banco isolado primeiro.
- [ ] Testar rollback ou procedimento de recuperacao.
- [ ] Validar login, 401/403, troca de conta e expiracao de token.
- [ ] Validar webhook, CORS e timeout na rede real.
- [ ] Validar health live e ready.
- [ ] Configurar logs com correlation ID.
- [ ] Confirmar que logs nao recebem passwords/JWTs.
- [ ] Validar backup com restauracao real em banco isolado.
- [ ] Documentar ultima pessoa que aprovou o release.

## Validacoes do repositorio

- [ ] `dotnet build`.
- [ ] `dotnet test`.
- [ ] Web `npm run build`.
- [ ] Web `npm run lint`.
- [ ] Mobile `npx tsc --noEmit`.
- [ ] Mobile `npm run lint`.
- [ ] Auditoria .NET sem vulnerabilidades criticas/altas.
- [ ] Auditoria npm sem vulnerabilidades criticas/altas.
- [ ] Revisar migracoes adicionadas desde a ultima release.
- [ ] Confirmar que nenhum migration foi aplicado sem backup.
