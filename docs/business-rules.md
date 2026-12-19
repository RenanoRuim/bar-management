# Regras de negócio e decisões

Este documento separa fatos informados pelo proprietário de decisões que ainda precisam ser tomadas. Não presumir que um ponto pendente já seja uma regra.

## Confirmado

- O primeiro módulo será um controle de estoque de produtos.
- Cada item de estoque tem ID, nome, quantidade inteira, setor e histórico. Itens do Bar exigem preço de venda positivo e tipo Bebidas/Lanches/Doces; itens da Cozinha não exigem preço nem categoria comercial.
- O ID é gerado pelo sistema e não pode ser alterado.
- Admin pode alterar nome e, para itens do Bar, preço e tipo. O saldo só muda por movimento explícito.
- A quantidade é inteira, aceita zero e não aceita valores negativos.
- Bar e Cozinha têm saldos e históricos isolados. Depois do cadastro, a quantidade muda por movimentos explícitos de entrada, retirada ou ajuste compensatório; não por edição direta do cadastro.
- Retirada exige quantidade positiva e só é aceita se houver saldo suficiente; se duas retiradas disputarem o último item, uma pode vencer e a outra recebe conflito.
- Toda retirada exige motivo `Venda`, `ConsumoInterno` ou `Perda`. Motivos inválidos são rejeitados.
- Saídas de venda e consumo interno baixam o saldo imediatamente. Consumo interno cria revisão pendente para Admin na mesma transação; aprovação ou rejeição exige motivo e não altera o saldo.
- Se uma saída rejeitada precisar de correção, Admin registra ajuste compensatório com delta assinado, justificativa, operationId e vínculo ao movimento original. Nenhum movimento é apagado e rejeição nunca repõe saldo silenciosamente.
- Cada movimento recebe um UUID de operação; repetir o mesmo comando com o mesmo UUID não pode duplicar a alteração.
- Excluir um produto significa inativá-lo, preservando o produto e seu histórico.
- O preço de venda precisa ser maior que zero.
- Os tipos iniciais são Bebidas, Lanches e Doces.
- O produto atende um pequeno bar/restaurante.
- Haverá app Android para funcionários e responsáveis e painel web administrativo.
- O backend centralizado usará PostgreSQL.
- Cerca de quatro celulares poderão ser usados ao mesmo tempo, com login próprio por pessoa.
- O app Android terá suporte offline limitado.
- O backend é a fonte oficial dos dados.
- O estoque será validado no servidor.
- Vendas registradas offline não podem ser descartadas silenciosamente; divergências devem ir para resolução.
- Vendas offline precisam manter a atribuição ao usuário que as registrou.
- O login usa ASP.NET Core Identity e JWT Bearer com expiração finita; quando o token expira, o usuário autentica novamente. Não há refresh token nesta etapa.
- Não há cadastro público. O primeiro Admin é criado por comando local de uso único; Admin cria contas com papel Funcionário.
- Admin administra produtos, contas, mesas e o catálogo de pratos, consulta dados financeiros quando esse módulo existir, registra entradas e revisa consumo interno e fechamentos. Funcionário consulta os dois setores, registra retiradas, anota pedidos de mesa e fecha contas.
- Funcionário não acessa financeiro, não registra pagamentos, não altera preços de cadastro nem valida operações. Ambos os papéis podem criar pedidos, alterar itens enquanto abertos e fechar contas; todo fechamento fica pendente de validação do Admin, inclusive o feito por Admin.
- Cada item de pedido guarda nome e preço aplicados no momento em que é adicionado; totais e subtotais são calculados pela API e não mudam quando o preço de catálogo muda.
- Adicionar produto do Bar a um pedido baixa o estoque imediatamente, uma única vez por `operationId`, na mesma transação que grava o movimento de saída e o item. Sem saldo suficiente, a operação falha sem item parcial nem movimento. Pratos têm catálogo comercial próprio, gerido por Admin, e não estão vinculados à Cozinha; vendê-los não baixa estoque da Cozinha.
- Reduzir/remover quantidade de item em pedido aberto cria evento append-only com motivo e autor. Não repõe estoque automaticamente. Se o Admin decidir corrigir o saldo, registra compensação explícita ligada ao movimento de venda. Nenhum item, movimento ou venda anterior é apagado.
- Admin pode validar um fechamento pendente ou devolvê-lo para correção com justificativa. A devolução reabre o mesmo pedido; a venda devolvida e seus detalhes permanecem no histórico. Um fechamento subsequente cria novo registro pendente.
- Produtos e movimentos anteriores à separação são atribuídos ao Bar. Movimentos antigos permanecem disponíveis com motivo/autor nulos quando esses dados não existiam.
- Todo novo movimento de estoque iniciado na API registra o usuário das claims validadas; os movimentos históricos existentes permanecem com autor nulo.
- O financeiro usa BRL e valores monetários `decimal/numeric(12,2)`, arredondados com Half-Up em duas casas.
- Somente Admin acessa endpoints financeiros. Todo lançamento, pagamento, ajuste, cancelamento e estorno registra autor autenticado.
- A venda validada cria automaticamente uma conta a receber pendente vinculada ao `saleId`. A venda pendente não gera receita confirmada.
- Contas a receber e pagar usam estados `Pendente`, `Parcial`, `Pago`, `Vencido` e `Cancelado`.
- Recebimentos e pagamentos podem ser parciais ou integrais e divididos entre Dinheiro, PIX, cartão de débito ou cartão de crédito.
- Não há parcelamento automático, abertura/fechamento de caixa diário ou cálculo de lucro contábil nesta fase.
- Contas a pagar usam categoria de despesa, descrição, valor, competência, vencimento e fornecedor opcional. Recorrência e anexos ficam fora do escopo.
- Categorias iniciais são gerenciadas pelo Admin. Ajustes, cancelamentos e estornos são append-only; registros originais permanecem.
- Pagamentos têm retry por `operationId`. Estorno altera apenas o estado auditável do pagamento original.
- Relatórios financeiros usam `[start, end)` em UTC e intervalo máximo de 366 dias. O padrão do painel web é o mês atual UTC.
- Vendas validadas contam como receita confirmada pela data `ReviewedAtUtc`. Pendentes são informadas separadamente pela data `CreatedAtUtc` e não contam como confirmadas. Devolvidas são excluídas da receita confirmada pela data `ReviewedAtUtc`.
- Receitas/despesas por competência usam `CompetenceDateUtc` e o valor ajustado do lançamento. Cancelados são excluídos.
- Entradas/saídas realizadas usam pagamentos confirmados pela data efetiva `PaidAtUtc`; estornos são excluídos do realizado.
- Vencidos usam `DueDateUtc` antes da data atual UTC e somente saldo ajustado não pago.
- Comparação usa o período imediatamente anterior com a mesma duração.
- Dashboard não calcula lucro. Custos de aquisição, folha, impostos e critérios contábeis completos não estão registrados.
- Jornada usa turnos individuais associados ao usuário autenticado. Funcionário inicia/encerra próprios turnos e intervalos.
- Intervalos são múltiplos por turno e precisam ser encerrados antes da saída do turno.
- Múltiplos turnos fechados podem existir no mesmo dia. Nova entrada é bloqueada enquanto houver turno aberto.
- Instantes são persistidos em UTC e apresentados em `America/Sao_Paulo`.
- Admin consulta a equipe e corrige turnos/intervalos diretamente com justificativa. Correções são append-only e não substituem o registro original.
- Não há aprovação por segundo Admin, fechamento de período, folha, horas extras legais, impostos, descontos ou benefícios.
- Totais simples exibem duração bruta, intervalos e duração líquida por turno. Retenção é indefinida sem exclusão física.
- Cardápio diário reutiliza exclusivamente `menu_dishes`; não cria nem duplica o catálogo de pratos.
- O dia é definido por `America/Sao_Paulo` e representado por `DateOnly` no formato `yyyy-MM-dd`.
- Há um cardápio por data. Estados confirmados: `Rascunho` e `Publicado`; rascunhos podem ser editados e publicados somente por Admin.
- Copiar um cardápio cria novo rascunho para outra data. Cardápio publicado não volta para rascunho nem aceita edição direta.
- Itens guardam nome, preço, ordem e disponibilidade no cardápio. Preço diário congelado na publicação não altera pedidos antigos nem é substituído por alterações posteriores do catálogo.
- Admin e Funcionário podem alterar disponibilidade. Quando existe cardápio publicado no dia, prato ausente ou indisponível não pode ser adicionado ao pedido. Sem cardápio publicado, o catálogo atual permanece disponível.
- O cardápio desta fase é interno no web/mobile autenticado; não há divulgação pública, PDF, imagem ou link.
- Preparação para produção é uma auditoria local; não constitui conformidade ou prontidão para internet.
- Login pode ser limitado por IP e contas podem ser bloqueadas pelo Identity. JWT nao possui revogacao imediata nesta fase.
- `/health/live` representa o processo; `/health/ready` representa PostgreSQL. Não devem expor secrets ou stacks.
- Corpos HTTP, timeout e CORS devem ser configurados; HTTPS externo ainda nao foi validado.
- Backup, restauracao, RPO, RTO, responsavel operacional e topologia nao podem ser presumidos.
- Suporte offline Android aprovado: cache de produtos/pratos e outbox de entrada/saída de jornada. Estoque, consumo interno e fechamento continuam online-only.
- Criar pedido offline gera somente rascunho local; nao cria pedido nem baixa estoque no servidor.
- Retirada/perda e consumo interno nao sao enfileirados nesta fase.
- A fila offline e privada ao usuario que iniciou, preserva operationId/autor e nao e apagada em troca de conta enquanto houver pendencias.
- Erros permanentes ficam visiveis em `precisa_atencao`; token expirado exige reautenticacao online.

## Pendente

- Limite de caracteres e política para nomes duplicados de produto.
- Limite e precisão decimal do preço, além da moeda exibida.
- Quem pode consultar e administrar produtos arquivados.
- Política para reutilizar/restaurar produtos inativos.
- Estratégia de revogação de JWT antes da expiração e política de recuperação de conta.
- Regras adicionais de cadastro/alteração além dos campos e validações já confirmados.
- Parcelamento automático, descontos, gorjetas, integração bancária e caixa por turno/diário.
- Regras futuras de receitas e consumo da Cozinha.
- Identificadores, retenção e auditoria de registros.
- Quem pode resolver conflitos offline e qual processo será usado.
- Tratamento de sessão ao compartilhar ou trocar celulares.

As regras pendentes devem ser discutidas antes de serem transformadas em entidades, endpoints ou telas.
