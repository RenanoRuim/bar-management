# Requisitos e escopo inicial

## Objetivo

Preparar a base técnica para um sistema centralizado de gerenciamento de um pequeno bar/restaurante, sem antecipar regras de negócio que ainda não foram definidas.

## Contexto e plataformas

- Aplicativo Android para funcionários e responsáveis.
- Painel web administrativo.
- Backend centralizado em ASP.NET Core.
- PostgreSQL como banco de dados.
- Aproximadamente quatro celulares usados simultaneamente, cada um com login próprio.
- Suporte offline limitado no Android; o painel web depende de conexão.

## Tecnologias acordadas

- Backend: C#, .NET 10 LTS, ASP.NET Core Web API, Entity Framework Core, Npgsql, Swagger/OpenAPI e xUnit.
- Mobile: React Native, Expo, TypeScript e Expo Router.
- Web: React, TypeScript e Vite.
- Git e VS Code; Docker poderá ser avaliado futuramente.

## Escopo atual

- Controle de estoque separado entre Bar e Cozinha, com telas, consultas, saldos e histórico por setor.
- Entidade compartilhada e regras de movimento reutilizadas pelos setores.
- Quantidades inteiras; Bar mantém preço positivo e tipo Bebidas/Lanches/Doces. Cozinha não tem preço/categoria comercial.
- Separação inicial do backend em API, Application, Domain e Infrastructure.
- Entidade inicial de produto, regras básicas e mapeamento do DbContext.
- API para cadastrar, consultar, atualizar detalhes e inativar produtos.
- Entradas e retiradas de estoque com histórico, validação atômica de saldo e idempotência por UUID de operação.
- Health check e documentação Swagger em desenvolvimento.
- Login com ASP.NET Core Identity e JWT finito; Admin cria contas de Funcionário.
- Autorização por papel na API e registro do autor autenticado nos novos movimentos.
- Telas de login no web e mobile; token web em memória e token mobile no Expo SecureStore.
- Um endpoint demonstrativo não relacionado ao domínio do bar.
- Testes HTTP de autenticação, autorização, criação de funcionário e autoria dos movimentos.
- Frontends web e mobile conectados ao inventário com ações condicionadas ao papel.
- Saídas com motivo Venda, ConsumoInterno ou Perda; consumo interno baixa o estoque imediatamente e cria revisão pendente de Admin.
- Rejeição de consumo não desfaz a saída; Admin pode registrar ajuste compensatório com delta, justificativa, operação idempotente e vínculo à saída rejeitada.
- Migration aditiva atribui produtos existentes ao Bar e mantém movimentos existentes sem motivo/autor quando indisponíveis.
- Documentação de arquitetura, requisitos, decisões de negócio conhecidas e plano offline.
- Fase 4 financeira mínima: contas a pagar/receber, pagamentos parciais, split manual, estornos, cancelamentos e categorias administradas por Admin.
- Fase 5 mínima: dashboard Admin de vendas validadas/pendentes/devolvidas, competência, caixa realizado, vencidos, saldos abertos e comparação com período anterior.
- Fase 6 mínima: cardápio diário interno por data, estados Rascunho/Publicado, snapshot de nome/preço, ordem, disponibilidade e copy do dia anterior.
- Fase 7 mínima: turnos próprios, intervalos múltiplos, consulta da equipe pelo Admin e correções auditáveis sem folha ou horas extras legais.
- Fase 8 mínima: cache SQLite de catálogo, outbox limitada para entrada/saída de jornada e rascunho local de pedido sem envio.
- Fase 9: preparação técnica local, auditoria de segurança/operacao, health liveness/readiness, rate limit e documentação de release.

## Fora do escopo atual

Pedidos, vendas, estoque, financeiro, cardápio e jornada são módulos separados. O financeiro não é criado por venda pendente: após validação pelo Admin, uma venda validada gera conta a receber pendente; pagamento posterior registra entrada e atualiza o saldo do lançamento. Não há caixa diário, lucro contábil, relatórios avançados, parcelamento automático, impostos ou folha de pagamento nesta fase. O dashboard separa competência e caixa realizado e não apresenta lucro sem custos completos. O cardápio diário é interno, usa `America/Sao_Paulo`, não gera estoque da Cozinha e não possui exportação pública nesta fase. Jornada registra turnos/intervalos em UTC, apresenta em `America/Sao_Paulo`, não calcula horas extras legais e não fecha folha. Refresh tokens e fila/sincronização offline continuam fora do escopo.

## Pontos a decidir antes dos módulos

- Precisão, moeda e limite máximo do preço.
- Comprimento máximo e política de nomes duplicados.
- Reativação e consulta de produtos inativos.
- Revogação antecipada de JWT e política de recuperação de conta.
- Regras de cadastro, preço, venda, pagamento, cancelamento e fechamento.
- Regras futuras para receitas, consumo e reposição de insumos da Cozinha.
- Retenção, auditoria, backup e requisitos de privacidade.
- Política para dispositivos compartilhados, sessões expiradas e troca de usuário.
- Como apresentar e resolver conflitos de sincronização offline.
- Ambientes e processo de implantação/monitoramento.
