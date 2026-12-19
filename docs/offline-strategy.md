# Estrategia offline limitada do Android

## Decisoes aprovadas

O app mobile usa SQLite via `expo-sqlite` para cache e uma outbox persistente limitada. O backend continua sendo a fonte oficial. O painel web continua online.

| Operacao | Offline nesta fase | Comportamento |
|---|---|---|
| Consultar produtos e pratos | Aprovado | Cache local com timestamp; a interface identifica dados possivelmente desatualizados |
| Retirada/perda de estoque | Nao aprovado | A operacao deve ser feita online |
| Consumo interno | Nao aprovado | A operacao deve ser feita online |
| Criar ou alterar pedido | Apenas rascunho local aprovado | Rascunho nao envia nem baixa estoque; deve ser recriado no servidor |
| Fechar conta/venda | Nao aprovado | Exige conexao |
| Entrada/saida de jornada | Aprovado | Entrada/saida persistida em outbox com UUID |
| Intervalos de jornada | Nao aprovado | A confirmacao solicitada permitiu apenas entrada/saida |

## Cache de catalogo

`catalog_cache` guarda produtos e pratos retornados pela API com `cached_at_utc`. Ao falhar a leitura online, o app usa o cache para consulta. O cache nao autoriza estoque nem confirma disponibilidade atual. Pratos indisponiveis no servidor podem continuar visiveis no cache ate a proxima sincronizacao.

## Outbox de jornada

`work_outbox` guarda:

- `operation_id`: UUID gerado uma unica vez pela app;
- `user_id`: usuario que iniciou a operacao;
- `type`: entrada ou saida de turno;
- `payload_json`: instante local convertido para ISO UTC;
- instante de criacao, estado, tentativas e ultimo erro.

Estados: `pendente`, `sincronizando`, `sincronizada` e `precisa_atencao`.

Ao reconectar, a app usa o mesmo `operationId` em todos os retries. O servidor deriva autoria da claim JWT e aplica sua idempotencia. Se o servidor processar antes de uma resposta timeout, o retry retorna ou identifica a operacao ja aplicada sem criar registro duplicado.

## Sessao e troca de conta

Login exige conexao. JWT valido fica protegido pelo Expo SecureStore. Operacoes pendentes ficam privadas por `user_id` na outbox. Enquanto existirem itens nao sincronizados ou com necessidade de atendimento para o usuario atual, o logout/troca de conta e bloqueado.

O token expirado nao sincroniza. A operacao fica em `precisa_atencao` com orientacao de reautenticar. Depois de reautenticar, a sincronizacao deve preservar a autoria original da fila. Um novo usuario nao pode enviar nem ver private os itens pendentes do usuario anterior.

## Conflitos e erros permanentes

Erros de rede mantem a operacao `pendente` e permitem nova tentativa. Respostas 401/403 ou erros permanentes do servidor colocam o item em `precisa_atencao`. O app nao apaga nem reconcilia a operacao automaticamente.

O servidor rejeita dados invalidos como turno aberto duplicado, horario invalido ou usuario sem permissao. Esses motivos ficam visiveis na fila para revisao explicita.

## Dispositivos compartilhados

O dispositivo pode ser compartilhado; SecureStore protege o token atual e SQLite guarda dados locais da app. A fila nao e apagada no logout bloqueado. O dono da fila deve reautenticar antes da sincronizacao. Dados locais nao sao atribuidos automaticamente ao proximo usuario.

## Retencao

Itens sincronizados podem ser mantidos como trilha local, mas nao sao reenviados. Pendencias e itens em atencao sao mantidos indefinidamente ate sincronizacao ou resolucao explicita. A limpeza automatica nao e usada nesta fase.

## Limitacoes

- Leitura em cache nao garante estoque atual.
- Rascunho de pedido nao existe no servidor e nao baixa estoque.
- Estoque, consumo interno e fechamento continuam online-only.
- Intervalos offline nao foram implementados.
- Nao foi realizada validacao de rede instavel em hardware nesta entrega.
- Pagamentos financeiros nao entram na outbox.
- Nenhuma migration do servidor foi criada pela Fase 8.
