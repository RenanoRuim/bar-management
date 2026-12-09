# Estratégia offline do Android

## Decisão

A arquitetura será **online-first**, com suporte offline limitado no aplicativo Android. O backend é a fonte oficial dos dados. O painel web não terá modo offline.

## Planejamento (não implementado)

1. Usar SQLite por meio de `expo-sqlite` para dados locais necessários.
2. Manter uma cópia local do catálogo de produtos para consulta durante indisponibilidade.
3. Gravar vendas feitas offline em uma fila persistente.
4. Dar a cada operação um identificador único gerado pelo cliente.
5. Sincronizar automaticamente quando a conexão retornar, com idempotência no backend para impedir duplicação quando uma operação for reenviada.
6. Preservar em cada venda o identificador do usuário que a registrou.
7. Validar estoque no servidor; a cópia local não autoriza assumir disponibilidade.
8. Encaminhar conflitos para resolução explícita, sem descartar vendas silenciosamente.

Nenhum armazenamento SQLite, fila, identificador, endpoint de sincronização, política de retry ou mecanismo de idempotência foi criado nesta etapa.

## Riscos e cuidados

- **Dispositivos compartilhados:** sem encerramento de sessão e identificação claros, uma operação pode ser associada à pessoa errada. O desenho de sessão deve considerar troca de usuário e dados locais remanescentes.
- **Sessões offline:** autenticação expirada, usuário removido ou dispositivo perdido podem deixar operações locais pendentes. Definir política de acesso, bloqueio, expiração e limpeza segura antes de implementar.
- **Reenvio e duplicidade:** redes instáveis podem repetir requisições. A idempotência deve ser garantida e persistida no backend, não somente presumida pelo cliente.
- **Estoque divergente:** catálogo e quantidades locais ficam desatualizados; a validação do servidor poderá rejeitar ou sinalizar uma operação depois da reconexão.
- **Conflitos:** deve existir processo visível de resolução e trilha de auditoria. Dados pendentes não devem desaparecer por falha ou limpeza automática.
- **Proteção de dados:** SQLite em aparelhos compartilhados exige avaliar armazenamento de identificadores, dados de venda, acesso físico e limpeza no logout.

As regras de expiração, resolução, retentativas e proteção local continuam pendentes de decisão; este plano não escolhe silenciosamente essas políticas.
