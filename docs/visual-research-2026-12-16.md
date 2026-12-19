# Pesquisa Visual de Referências — Bar Management V2 ("Balcão Noturno")

**Data da consulta:** 2026-12-16 (fuso `America/Sao_Paulo`)
**Escopo:** Etapa 1 — estudo de produtos reais de gestão para bares/restaurantes e referências de UI (POS, mapas de salão, KDS, dashboards financeiros/editoriais e registro de ponto mobile).

> **Nota de transparência metodológica:**
> - **Imagens inspecionadas diretamente:** as duas referências de UI enviadas na sessão (Dashboard SaaS dark mode e tela de PDV/Transação "Velouré") e as páginas públicas visitadas em navegador real com verificação de host para `https://saipos.com` (`/sistema/comanda-digital`), `https://consumer.com.br` (`/comanda-mobile` e `/sistema-para-restaurantes`), `https://goomer.com.br` (`/cardapio-digital-tablet`) e `https://www.7shifts.com` (`/time-clocking-software-7punches/`, após `404` na rota antiga `/time-clocking`).
> - **Referências complementadas via pesquisa web + documentação pública de produto:** `https://squareup.com/us/en/point-of-sale/restaurants`, `https://pos.toasttab.com/products/point-of-sale`, `https://abrahao.com.br`, `https://www.linx.com.br` (Linx Degust / TOTVS Chef), `https://barsys.com` / `https://barsy.eu` e sistemas editoriais/financeiros (Stripe, Ramp, Linear). Nenhum asset, ícone, foto ou layout literal de terceiros foi copiado para o projeto.

---

## 1. Produtos de gestão para bares e restaurantes

### 1.1 Square for Restaurants
- **Fonte:** `https://squareup.com/us/en/point-of-sale/restaurants` — consultado em 2026-12-16.
- **O que resolve bem:**
  - **Mapa de salão (`Floor plan`) com leitura imediata:** cada mesa/banqueta funciona como um bloco vivo exibindo identificador, estado cromático e cronômetro de permanência (`0:28`, `1:05`), diferenciando mesas livres (neutras, sem timer) de mesas ocupadas e contas aguardando fechamento.
  - **Comanda ancorada à direita:** separação nítida entre catálogo (esquerda) e conta aberta (direita) com subtotal/total em destaque e CTA único de fechamento na base.
  - **Dashboard operacional enxuto:** poucos KPIs de alto impacto no topo acompanhados de tabela limpa de contas abertas.
- **O que NÃO deve ser copiado:**
  - Texto branco sobreposto diretamente a fotos escuras/coloridas na grade de itens (prejudica contraste rápido);
  - Múltiplas cores saturadas de categoria competindo simultaneamente (azul, roxo, magenta, laranja, verde).
- **Tradução para o Balcão Noturno:**
  - Substituir a lista simples de mesas em `OperationsPage` (web) e `OrdersScreen` (mobile) por uma **grade/mapa de cartões de mesa** que mostre imediatamente **Livre** vs. **Ocupada**, **total parcial em BRL** e **tempo desde a abertura** (`há 42 min` / `1 h 15 min`), mantendo a paleta restrita a osso/superfície clara para mesas livres e destaque em cobre/âmbar para mesas com pedido aberto.

### 1.2 Toast POS
- **Fonte:** `https://pos.toasttab.com/products/point-of-sale` — consultado em 2026-12-16.
- **O que resolve bem:**
  - **Densidade operacional sem desperdício:** painel da comanda com cabeçalho claro (mesa, horário, status), itens tabulares alinhados e ações secundárias discretas em pílulas/menus, deixando o botão primário de fechamento com o valor total como protagonista.
  - **KDS e indicadores de tempo:** cronômetros tabulares monoespaçados para leitura rápida à distância no balcão.
- **O que NÃO deve ser copiado:**
  - Matriz de botões ultra-saturados (verde-limão, amarelo vivo, laranja fluorescente) que exige memorização visual e conflita com a sobriedade do Balcão Noturno;
  - Excesso de micro-botões administrativos expostos ao mesmo tempo para qualquer operador.
- **Tradução para o Balcão Noturno:**
  - Números tabulares (`tabular-nums`) em monoespaçada para tempos de mesa, quantidades e valores; rebaixamento de ações secundárias/destrutivas ("Reduzir", "Inativar") para botões neutros/menus secundários, reservando o vermelho apenas à confirmação explícita.

### 1.3 Saipos (Gestão, CMV e App Garçom)
- **Fonte:** `https://saipos.com/` e `https://saipos.com/sistema/comanda-digital` — inspecionado em navegador em 2026-12-16.
- **O que resolve bem:**
  - **Hierarquia entre KPI primário e KPIs secundários:** no painel administrativo desktop, o indicador principal recebe superfície escura/destaque enquanto os demais permanecem em cartões claros de apoio, evitando que 6 números gritem no mesmo volume.
  - **Alvos grandes no mobile (`Saipos Garçom`):** grade de mesas em blocos largos fáceis de tocar com uma mão em movimento, acompanhada de resumo rápido de ocupação (`X livres / Y ocupadas`).
- **O que NÃO deve ser copiado:**
  - Quadrados de mesa no mobile que mostram *apenas* o número sem total parcial nem tempo de abertura;
  - Poluição institucional (azul royal saturado, banners flutuantes, gradientes promocionais).
- **Tradução para o Balcão Noturno:**
  - No mobile (`OrdersScreen`), organizar as mesas em **grade de 2–3 colunas** com alvo ≥ 48px, resumo de salão no cabeçalho (`X ocupadas · Y livres`) e metadados reais dentro de cada cartão (status, total parcial e tempo aberto). No `FinancePage`, criar hierarquia clara entre indicadores principais e secundários sem buracos de grade.

### 1.4 Consumer (Mapa de Mesas e Comanda Mobile)
- **Fonte:** `https://consumer.com.br/`, `https://consumer.com.br/comanda-mobile` e `https://consumer.com.br/sistema-para-restaurantes` — inspecionado em navegador em 2026-12-16.
- **O que resolve bem:**
  - **Distinção explícita entre mesas em atendimento e mesas livres:** agrupamento/sinalização visual imediata (rótulo `LIVRE` vs. mesa ativa) e sinalização clara quando uma conta já foi fechada/aguarda validação.
  - **Rodapé binário em telas móveis:** ações de confirmação/cancelamento fixas na base da tela, evitando que o operador precise rolar até o fim de um formulário longo para salvar.
- **O que NÃO deve ser copiado:**
  - Blocos magenta/roxo vibrantes com micro-botão `Ver +` inferior a 32px (ruim para ergonomia de toque);
  - Falta de valor acumulado nos cartões do mapa de salão.
- **Tradução para o Balcão Noturno:**
  - Se houver venda pendente de validação do Admin (quando visível para Admin via `/api/sales/pending`), ou pedido aberto na mesa (`/api/tables/{id}/orders`), sinalizar o status com badge semântico claro; manter rodapé sticky nos modais/sheets de cadastro de produto tanto no mobile quanto no web responsivo (390px).

### 1.5 Goomer & Abrahão (Cardápio Digital e Painel Analítico)
- **Fontes:** `https://goomer.com.br/`, `https://goomer.com.br/cardapio-digital-tablet` e `https://abrahao.com.br/` — consultados em 2026-12-16 (`goomer.com.br` inspecionado em navegador).
- **O que resolve bem:**
  - **Gestão rápida de disponibilidade ("esgotar/disponibilizar" em 1 toque):** clareza entre o que está publicado para o serviço do dia e o que está esgotado, com miniatura limpa ao lado do nome e preço alinhado.
  - **Contraste escuro + superfície clara:** o painel analítico do Goomer usa navegação lateral enxuta e cabeçalho limpo, sem bordas duplas desnecessárias.
- **O que NÃO deve ser copiado:**
  - Estética promocional de autoatendimento (preço "de/por" riscado, banners publicitários de hambúrguer, CTAs em azul elétrico), pois o Bar Management V2 é uma ferramenta interna de operação, não cardápio público B2C.
- **Tradução para o Balcão Noturno:**
  - Em `MenuPage` (web) e `MenuScreen` (mobile), alinhar os controles de data de forma amigável (`dd/mm/aaaa` em pt-BR, atalhos rápidos como Ontem/Hoje/Amanhã), eliminar o botão redundante "Novo prato" quando o formulário já está em modo de criação e manter a troca de disponibilidade com feedback imediato e sem botão vermelho agressivo na linha.

### 1.6 TOTVS Chef / Linx Degust PDV
- **Fonte:** `https://www.linx.com.br` (documentação pública Linx Degust / TOTVS Food Service) — consultado em 2026-12-16.
- **O que resolve bem:**
  - **Estados operacionais bem definidos no salão:** *Disponível*, *Ocupada*, *Aguardando fechamento*, com filtros rápidos de visualização no salão para achar mesas abertas rapidamente.
  - **Cadastro rápido de mesas:** fluxo enxuto para o administrador incluir/gerenciar mesas sem sair da tela de operação.
- **O que NÃO deve ser copiado:**
  - Jargão técnico/legado de ERP (`[F3]`, `[F8]`, códigos internos de tabela `Ref. U-XXXX`, parâmetros expostos na tela principal).
- **Tradução para o Balcão Noturno:**
  - Remover completamente vazamentos técnicos da interface (`SecureStore`, URL crua de `Servidor: http://...` exposta fora de bloco avançado, `Formato AAAA-MM-DD`, `Ref. XXXXXXXX` em Equipe/Usuários) e substituir por linguagem operacional humana em português do Brasil.

### 1.7 BarSys / Barsy.POS
- **Fontes:** `https://barsys.com` e `https://barsy.eu` — consultados em 2026-12-16.
- **O que resolve bem:**
  - **Identidade noturna de coquetelaria (`Barsys`) combinada à rapidez de estoque/PDV (`Barsy.POS`):** contraste de superfícies escuras com acentos quentes âmbar/cobre no cromo, aliado a listagens de inventário com indicadores claros de saldo crítico/zerado e filtros rápidos por categoria de bebida.
- **O que NÃO deve ser copiado:**
  - Fotografia lifestyle de marketing ocupando área útil de trabalho ou telas 100% pretas em tabelas longas de back-office (causam fadiga visual na leitura prolongada de estoque e financeiro).
- **Tradução para o Balcão Noturno:**
  - Preservar o equilíbrio já aprovado: **cromo obsidiana (`#0B110E`)** na moldura/navegação/faixa de pulso operacional e **osso mineral (`#E8E5DC` / `#F7F5EF`)** nas áreas densas de leitura e formulários, refinando o uploader de foto de produto para parecer componente nativo do sistema.

---

## 2. Referências de UI (Dashboards, PDV, Ponto e Sala de Controle)

### 2.1 Referência enviada 1 — Dashboard SaaS Escuro (Dribbble / Conceito)
- **Fonte:** Imagem enviada na sessão (`media_1797435555018_04f79747.jpg`) — analisada em 2026-12-16.
- **O que resolve bem:**
  - Agrupamento de um número-chave principal acompanhado de variação percentual e subdivisão horizontal em 4 métricas correlatas separadas por divisórias verticais sutis (padrão já próximo da nossa `.ops-band`).
  - Seletor compacto de período alinhado ao cabeçalho da seção financeira.
- **O que NÃO deve ser copiado:**
  - Gradientes neon roxo/rosa/azul, gráficos de anéis concêntricos decorativos de baixa precisão analítica, emojis no título (`Welcome back!`) e cards promocionais/bloqueios artificiais (`Unlock Pro`).
- **Tradução para o Balcão Noturno:**
  - No `FinancePage`, alinhar o filtro de período diretamente ao cabeçalho do relatório financeiro e exibir a comparação com o período anterior (`comparison.*`) como variação clara ao lado dos indicadores reais, sem inventar séries temporais diárias que a API não retorna.

### 2.2 Referência enviada 2 — Tela PDV / Transação "Velouré" (Dribbble / Conceito)
- **Fonte:** Imagem enviada na sessão (`media_1797435555028_a6aca82b.webp`) — analisada em 2026-12-16.
- **O que resolve bem:**
  - **Contraste entre trilho lateral escuro e área operacional clara:** exatamente a arquitetura cromática que sustenta o Balcão Noturno.
  - **Chips de filtro com contagem** no topo do catálogo e **painel da conta à direita** com controles `− 1 +` limpos, subtotal/total bem hierarquizados e botão primário único na base.
- **O que NÃO deve ser copiado:**
  - Cor de acento roxa/índigo, cards gigantes de e-commerce de moda (baixa densidade para bar com dezenas de bebidas) e banner promocional na sidebar (`Premium AI Insights`).
- **Tradução para o Balcão Noturno:**
  - Manter a estrutura trilho obsidiana + canvas claro, aplicando a limpeza de controles `− 1 +` e hierarquia de total/fechamento na comanda aberta da mesa.

### 2.3 7shifts (`7punches`) — Registro de Ponto e Auditoria de Turnos Mobile
- **Fonte:** `https://www.7shifts.com/time-clocking-software-7punches/` — inspecionado em navegador em 2026-12-16.
- **O que resolve bem:**
  - **Estado do turno inequívoco no topo do mobile:** cartão principal deixa claro em 1 segundo se o colaborador está em turno aberto, em intervalo ou fora de turno, com um único CTA primário evidente.
  - **Histórico de turnos legível em telas estreitas (390px):** data e status no cabeçalho da linha/cartão, horários de entrada/saída e durações (bruto, intervalo, líquido) organizados em grade/linhas que **nunca espremem nem quebram unidades (`min`)** contra o badge lateral.
- **O que NÃO deve ser copiado:**
  - Métricas de gorjetas/estimativa salarial/horas extras legais (expressamente fora do escopo de negócio do Bar Management V2);
  - Paleta verde-menta/lilás.
- **Tradução para o Balcão Noturno:**
  - Reestruturar as linhas de histórico do `HoursScreen` (mobile) para separar cabeçalho (data + badge de status) das métricas tabulares de horário e duração, eliminando a quebra feia de `"min"`, além de adicionar ícones vetoriais limpos nas 4 abas inferiores (`Estoque`, `Mesas`, `Cardápio`, `Ponto`) mantendo o filete superior em cobre.

### 2.4 Dashboards Financeiros Editoriais / Sala de Controle (Stripe, Ramp, Linear)
- **Fontes:** Padrões de design documentados de Stripe Dashboard, Ramp e Linear (`https://linear.app`, pesquisa consolidada em 2026-12-16).
- **O que resolve bem:**
  - **Semântica rigorosa de cor:** verde exclusivo para valores efetivamente realizados/recebidos/pagos; âmbar/cobre para valores pendentes/em aberto; vermelho exclusivo para inadimplência/vencidos; tinta neutra para devoluções/histórico.
  - **Gráficos de barras horizontais de composição e barras comparativas período atual vs. anterior:** funcionam perfeitamente com dados agregados (como `receivablesByCategory`, `payablesByCategory`, `cashInflowsByMethod`, `cashOutflowsByMethod` e `comparison`), são responsivos em 390px, acessíveis para leitores de tela e dispensam bibliotecas pesadas de canvas.
  - **Botão de atualização discreto:** ícone de recarga no cabeçalho com `aria-label` (e pull-to-refresh no mobile), nunca um botão largo competindo com o CTA primário da página.
- **O que NÃO deve ser copiado:**
  - Sparklines ou curvas suavizadas fictícias quando o contrato da API retorna apenas totais agregados do período `[start, end)` e do período anterior.
- **Tradução para o Balcão Noturno:**
  - Reorganizar os KPIs do `FinancePage` em **grade 3 × 2 equilibrada** (sem buracos em 1440px), corrigir `"A receber em aberto"` de verde para neutro/âmbar e `"Recebíveis vencidos"` para vermelho quando `> 0`, e construir **visualizações gráficas nativas em CSS/SVG** para:
    1. **Comparativo Período Atual vs. Período Anterior** (`validatedSales`, `competenceReceipts`, `competencePayments`, `cashInflows`, `cashOutflows`) com barras pareadas e variação percentual;
    2. **Barras de Composição proporcional** por categoria e por meio de pagamento (`PIX`, `Dinheiro`, `Cartão`), com valores em BRL e participação percentual (`%`).
