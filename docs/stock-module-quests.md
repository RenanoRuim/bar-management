# Quests: backend do estoque

## Implementado nesta etapa

- CRUD de cadastro: criar, listar, consultar, atualizar detalhes e inativar.
- A quantidade não é substituída pelo `PUT`; muda por movimentos de entrada e retirada.
- Histórico de movimentos com saldo resultante.
- Atualização de saldo atômica no PostgreSQL e falha segura por saldo insuficiente.
- UUID de operação único para evitar repetição de um mesmo comando.
- Migrations aditivas para histórico, Identity, autoria e separação de setores. A migration mais recente mapeia produtos existentes ao Bar e não remove histórico.
- Setores Bar/Cozinha usam entidade compartilhada, com saldos e consultas isolados; produtos da Cozinha dispensam preço/categoria comercial.
- Saídas com motivos Venda, ConsumoInterno e Perda; consumo interno baixa imediatamente e gera pendência de revisão exclusiva do Admin.
- Aprovação/rejeição exige motivo e não altera saldo. Ajuste após rejeição é movimento compensatório assinado, auditável e idempotente.
- Testes xUnit de Domain e validação HTTP.

## Contratos HTTP

Base: `/api/products`.

Exceto `/health` e `POST /api/auth/login`, as rotas protegidas exigem `Authorization: Bearer <accessToken>`. Use um token Admin para criar/editar/inativar produtos e entradas; Admin ou Funcionário podem consultar e registrar retiradas.

| Método e rota | Função | Respostas esperadas |
|---|---|---|
| `POST /api/products` | Criar produto e registrar saldo inicial | 201, 400 |
| `GET /api/products` | Listar ativos | 200 |
| `GET /api/products/{id}` | Consultar ativo | 200, 404 |
| `PUT /api/products/{id}` | Alterar nome, preço e tipo; não altera saldo nem ID | 200, 400, 404 |
| `DELETE /api/products/{id}` | Inativar; não apaga | 204, 404 |
| `POST /api/products/{id}/entries` | Registrar entrada de estoque | 200, 400, 404, 409 |
| `POST /api/products/{id}/withdrawals` | Retirar estoque | 200, 400, 404, 409 |
| `GET /api/products/{id}/movements` | Consultar histórico do produto ativo | 200, 404 |

As rotas legadas acima continuam representando o Bar. Os endpoints novos aceitam `Bar` ou `Cozinha` em `/api/stock/{setor}`:

| Método e rota | Função | Autorização |
|---|---|---|
| `GET /api/stock/{setor}/products` | Consultar produtos ativos do setor | Admin/Funcionário |
| `POST /api/stock/{setor}/products` | Criar produto e saldo inicial | Admin |
| `PUT/DELETE /api/stock/{setor}/products/{id}` | Alterar detalhes/inativar | Admin |
| `GET /api/stock/{setor}/products/{id}/movements` | Histórico isolado | Admin/Funcionário |
| `POST /api/stock/{setor}/products/{id}/entries` | Registrar entrada | Admin |
| `POST /api/stock/{setor}/products/{id}/withdrawals` | Retirada com motivo | Admin/Funcionário |
| `GET /api/stock/{setor}/internal-consumption/reviews` | Listar pendências | Admin |
| `GET /api/stock/{setor}/internal-consumption/reviews/rejected` | Listar saídas rejeitadas para eventual ajuste | Admin |
| `POST /api/stock/{setor}/internal-consumption/reviews/{reviewId}` | Aprovar/rejeitar com motivo | Admin |
| `POST /api/stock/{setor}/products/{id}/adjustments` | Ajuste compensatório ligado à saída rejeitada | Admin |

Cadastro:

```json
{
  "name": "Suco de laranja",
  "quantity": 1,
  "salePrice": 7.5,
  "type": "Bebidas"
}
```

Entrada/retirada:

```json
{
  "operationId": "51c3fe75-e198-4781-b802-0dad37a47f79",
  "quantity": 1
}
```

Retirada exige também `"reason": "Venda"`, `"ConsumoInterno"` ou `"Perda"`. Para itens da Cozinha, não envie `salePrice` nem `type`; ambos permanecem obrigatórios para Bar. A decisão de revisão requer `{ "approved": false, "reason": "..." }`. Rejeitar não repõe o saldo. O ajuste separado recebe `operationId`, `compensatesMovementId`, `delta` inteiro assinado e `justification`.

Gere `operationId` uma vez por ação e preserve o mesmo valor ao repetir a requisição. Um novo movimento exige um novo UUID. Exemplo PowerShell para gerar um:

```powershell
[guid]::NewGuid()
```

Saldo insuficiente responde 409 Problem Details e inclui `currentQuantity`. Repetir operação idêntica com o mesmo UUID devolve o movimento existente sem alterar novamente o saldo. Reutilizar o UUID com outros dados devolve 409.

## Quest 1 — validar a concorrência você mesmo

1. Crie um produto com quantidade `1`.
2. Copie seu ID.
3. Envie, quase ao mesmo tempo, duas retiradas de quantidade `1`, cada uma com UUID diferente.
4. Espere um HTTP 200 e um HTTP 409.
5. Consulte o produto: o saldo deve ser zero. Consulte `/movements`: deve haver apenas uma retirada.
6. Repita exatamente um dos comandos usando o UUID original: o saldo não deve mudar e a resposta deve indicar reexecução.

**Por que funciona:** cada comando executa um único `UPDATE ... WHERE quantity >= amount`; o banco serializa as atualizações da mesma linha e reavalia a condição. Uma requisição atualiza o saldo. A outra encontra saldo insuficiente e não cria movimento.

## Quest 2 — fortalecer os testes

Os testes atuais validam regras do Domain e testes HTTP com SQLite temporário, incluindo login, 401/403, papéis, contas e autoria. Ainda falta validar concorrência e idempotência sob PostgreSQL real. Acrescente testes de integração com uma base PostgreSQL isolada para cobrir:

- uma retirada vence e a outra recebe conflito;
- mesma chave e mesmos dados não repetem o movimento;
- mesma chave com dados diferentes recebe conflito;
- falha ao salvar o movimento também reverte a atualização do saldo;
- produto inativo não recebe movimentos.

Não execute testes que apagam tabelas ou usam os dados normais de desenvolvimento. Use uma base separada e dados com IDs gerados pelo teste.

## Quest 3 — UX de erro e idempotência no cliente

Os clientes web e mobile já chamam a API com Bearer JWT e mostram telas de login; as ações da interface refletem os papéis, sem substituir a autorização do backend. Ainda falta tratar a repetição de operações após timeout com o mesmo UUID. Em especial:

- 409 de saldo insuficiente deve atualizar a quantidade mostrada e informar que outra operação consumiu o saldo;
- ao repetir uma requisição por timeout, reutilize o UUID original;
- crie um UUID novo apenas para uma ação nova.

Ambos devem chamar a API, nunca o PostgreSQL diretamente.

## Etapa 1 — identidade e autorização (implementada)

- ASP.NET Core Identity com IDs Guid e migration aditiva no PostgreSQL.
- JWT Bearer com expiração finita; não há refresh token.
- Primeiro Admin criado pelo comando local `create-admin`; sem cadastro público.
- Admin cria contas de Funcionário; o JSON não escolhe nem altera o papel.
- Consultas exigem autenticação; Admin administra produtos e entradas; ambos os papéis podem retirar estoque.
- Autor de movimentos novos vem das claims validadas; históricos mantêm autor nulo.
- `/health` e login são públicos; endpoints de produtos e histórico exigem token.

## Etapa 2 — estoque por setor (implementada)

- Bar/Cozinha não compartilham saldos; produtos e movimentos existentes ficam no Bar.
- Venda é motivo manual, não pedido/venda real. Pedido futuro debita Bar apenas uma vez ao adicionar o item; venda de prato não baixa Cozinha automaticamente.
- Revisão de consumo não muda estoque; qualquer correção exige ajuste compensatório.

## Decisões ainda pendentes

- Moeda, casas decimais e limite máximo do preço.
- Política para restaurar produto inativo.
- Comprimento máximo e duplicidade de nomes.
- Prazo de retenção do histórico.
- Como movimentos se relacionarão com vendas; nenhuma venda é criada por estas rotas.

## Não implementado

- Vendas efetivas, pedidos, pagamentos, receitas da Cozinha e sincronização offline.
- Idempotência para criar produto; o UUID de operação se aplica a movimentos de estoque.
- Paginação e filtros da listagem.
