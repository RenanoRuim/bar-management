# Bar Management V2 — Redesign UI/UX Implementation Plan

> **Goal:** Rebuild the web and mobile frontends with a modern, consistent design system, dedicated routes per module, and clear Admin/Funcionário separation — without changing any HTTP contract, business rule, permission, model, or calculation.
>
> **Architecture:** Web = React + TypeScript + Vite + react-router-dom (already installed) + CSS design tokens + reusable components. Mobile = React Native + Expo + Expo Router + separate screens in src/screens/ + bottom tab bar. Both consume the unchanged api/products.ts client (web gains a few missing wrapper functions).
>
> **Tech Stack:** React 19, TypeScript, Vite, react-router-dom 7, React Native, Expo 58, Expo Router, Expo SecureStore, expo-sqlite (existing).
>
> **Spec:** docs/superpowers/plans/2026-12-09-bar-management-redesign.md (this document) and the approved design summary presented to the user.

## Revisão aprovada — direção "Balcão Noturno"

Em 2026-12-10 o usuário aprovou iniciar a Fase 1 com uma direção mais futurista, rejeitando a leitura "verde + branco" genérica. A fundação passou a usar:

- Chrome (rail e topbar) em obsidiana `#0B110E`, com hairline `#22302A`.
- Canvas em osso mineral `#E8E5DC`; superfícies em `#F7F5EF`.
- Cobre `#C2652E` / `#E5A06A` como único sinal de ação e atenção; verde fica para positivo.
- Títulos em sans display (Segoe UI Variable Display, fallback system-ui); rótulos técnicos e números em monoespaçada com `tabular-nums`.
- Sem gradientes pesados, glassmorphism ou emojis. Ícones SVG inline próprios.

Status em 2026-12-10: Fases 1 (fundação), 2 (shell/navegação), 3 (helpers compartilhados) e 4 (todas as páginas web: Dashboard, Operação, Estoque, Aprovações, Cardápio, Equipe, Usuários e Financeiro) implementadas. Verificação web com `tsc`, `vite build`, `oxlint` e inspeção no navegador em 390/1200 px (dados autenticados simulados em página, pois não há credenciais reais). Fase 5 (mobile) em andamento.

Entregas desta rodada:

- `lib/format.ts`: BRL e inteiros via `Intl`, datas em `America/Sao_Paulo` e `monthRangeUtc` com fronteiras do mês local (o relatório financeiro deixa de receber `yyyy-MM-dd`).
- `lib/permissions.ts`: lista única de rotas Admin, consumível fora do router.
- `hooks/useApiResource.ts`: carregamento com descarte de resposta antiga, erro e recarga.
- `FormField`, `ConfirmDialog`, `ReasonDialog` e `DataTable`: campos associados a rótulo/erro, confirmação acessível e tabela que vira cartões no mobile.
- Dashboard: faixa escura de estoque com dados reais, indicadores Admin, aprovações com navegação real (sem botões mortos) e financeiro formatado.
- Operação: grade responsiva, mesas sem botão aninhado, confirmação de inativação em diálogo, seletor de pedido, itens em `DataTable` e catálogos com rolagem.
- Estoque: alternância Bar/Cozinha, tabela responsiva, diálogos únicos para cadastro/edição/movimento, confirmação de inativação e preço/saldo formatados.
- Aprovações: tabelas de consumo pendente e rejeitado, fechamentos em cartões com itens, motivos em `ReasonDialog`, ajuste compensatório em diálogo próprio e nomes de produto resolvidos pelo catálogo do setor em vez de GUID.
- Cardápio: data do serviço, rascunho/publicação/cópia, disponibilidade do dia, catálogo de pratos com criação/edição e tabela de serviço limitada aos itens do cardápio salvo.
- Equipe: intervalo de datas inclusivo em São Paulo, tabela responsiva, duração líquida/bruta/intervalo e correção de turno em diálogo próprio com justificativa obrigatória.
- Usuários: criação de conta de funcionário com requisitos de senha, confirmação do resultado e explicação estática de papéis/permissões — sem inventar listagem de contas.
- Financeiro: contas a receber/pagar com valores ajustado/pago/restante, pagamentos parciais e estorno, cancelamento com motivo, criação de conta a pagar e dashboard por período com dados exclusivos dos endpoints.

Pendente: todo o mobile (Fase 5).

---

## Global Constraints

- Do not alter HTTP contracts, business rules, permissions, models, or calculations.
- Web JWT stays in memory; mobile JWT stays in Expo SecureStore. No localStorage for JWT.
- No new unnecessary libraries. No lockfile changes unless a dependency is added (react-router-dom already added).
- No fake/mock production data. Dashboard uses only existing endpoints.
- No buttons without functional action. Do not hide errors. Do not reduce validation.
- Preserve offline strategy (cache, outbox, local draft) unchanged.
- No commit or push.

## Review Focus

1. JWT in memory (web) vs SecureStore (mobile) — storage must not change.
2. Admin-only routes (financeiro, usuarios, equipe, aprovacoes) must not be reachable by Funcionário in UI; API still enforces.
3. Dashboard must not invent faturamento/lucro/metas — only real endpoint values.
4. Mobile must not show financeiro to Funcionário.
5. Empty, loading, error states must exist on every screen.
6. Narrow screens (mobile/tablet) must remain usable.
7. Offline: cache marked possibly stale, outbox errors visible, drafts never confused with server-accepted actions.

---

## Etapa 1 — Fundação visual (Web)

### Task 1.1: Design tokens CSS

**Files:**
- Create: `frontend/web/src/css/tokens.css`

**Interfaces:** CSS custom properties para a direção "Balcão Noturno" (obsidiana `#0B110E`, osso `#E8E5DC`, cobre `#C2652E`/`#E5A06A`, verde de sucesso `#1F6B4C`, erro `#A64236`), tipografia (sans display + mono para dados), spacing, radius, shadows, touch target 44px, z-index. Reset global e utilitários (.sr-only, .card, .button, .alert, .badge, .dialog-backdrop, .dialog, .stat, .table-wrap, .page-heading).

- [x] Step 1: Write `tokens.css` with the full token system and component base classes.
- [x] Step 2: Run `npx.cmd tsc --noEmit -p tsconfig.app.json` → PASS (CSS has no TS, but confirms no breakage).
- [x] Step 3: Commit mental checkpoint (no git commit).

### Task 1.2: Reusable components (web)

**Files:**
- Create: `frontend/web/src/components/Button.tsx`
- Create: `frontend/web/src/components/Card.tsx`
- Create: `frontend/web/src/components/Alert.tsx`
- Create: `frontend/web/src/components/Badge.tsx`
- Create: `frontend/web/src/components/Dialog.tsx`
- Create: `frontend/web/src/components/index.ts`

**Interfaces:**
- `Button({ variant?: 'primary'|'secondary'|'danger', size?: 'small'|'medium', fullWidth?, disabled?, children, ...props })`
- `Card({ padded?, children, ...props })`
- `Alert({ kind?: 'error'|'success'|'warning', children, ...props })`
- `Badge({ kind?: 'pending'|'validada'|'devolvida'|'aberto'|'fechado'|'disponivel'|'indisponivel', children, ...props })`
- `Dialog({ open, onClose, title?, children })`

- [x] Step 1: Write all five components + index barrel export.
- [x] Step 2: Run `npx.cmd tsc --noEmit -p tsconfig.app.json` → PASS.
- [x] Step 3: Run `npx.cmd oxlint` → no errors (warnings acceptable).

### Task 1.3: Global App.css with tokens

**Files:**
- Modify: `frontend/web/src/App.css`

**Interfaces:** Apply tokens to .page, .topbar, .login-panel, .inventory, buttons, tables, dialogs, alerts. Responsive media queries for mobile/tablet/desktop.

- [x] Step 1: Rewrite App.css using var(--*) tokens, keeping existing responsive behavior.
- [x] Step 2: Run `npx.cmd vite build` → PASS.
- [x] Step 3: Run `npx.cmd oxlint` → no errors.

**Etapa 1 checkpoint:** Web foundation compiles, builds, and lints. No pages yet.

---

## Etapa 2 — Web

### Task 2.1: Auth context

**Files:**
- Create: `frontend/web/src/context/AuthContext.tsx`

**Interfaces:** `AuthProvider({ children })`, `useAuth()` returning `{ user, isAuthenticated, isAdmin, busy, error, login(email, password), logout(), clearError() }`. Token kept in module-level memory via `setAccessToken` from api/products.ts.

- [x] Step 1: Write AuthContext.
- [x] Step 2: Run tsc → PASS.

### Task 2.2: Layout, Sidebar, TopBar

**Files:**
- Create: `frontend/web/src/components/Layout.tsx`
- Create: `frontend/web/src/components/Sidebar.tsx`
- Create: `frontend/web/src/components/TopBar.tsx`

**Interfaces:**
- `Layout` renders Sidebar (collapsible drawer on mobile, persistent on desktop) + TopBar + Outlet + footer.
- `Sidebar({ open, onClose })` with nav groups: Visão geral, Operação (Mesas e pedidos), Estoque (Bar/Cozinha), Aprovações, Cardápio, Equipe, Financeiro (Admin), Usuários (Admin). Active item highlighted. User email/role + Sair button.
- `TopBar({ title, onMenuToggle })`.

- [x] Step 1: Write Layout, Sidebar, TopBar.
- [x] Step 2: Run tsc → PASS.

### Task 2.3: API client additions (web)

**Files:**
- Modify: `frontend/web/src/api/products.ts`

**Interfaces:** Add `RestaurantTable`, `DiningOrder` types and functions: `getTables`, `createTable`, `deactivateTable`, `getActiveOrders`, `createDiningOrder`, `addOrderItem`, `reduceOrderItem`, `closeDiningOrder`, `createMenuDish`, `updateMenuDish`, `createEmployee`. All call existing backend routes; no new HTTP contracts.

- [x] Step 1: Add types + functions.
- [x] Step 2: Run tsc → PASS.

### Task 2.4: LoginPage

**Files:**
- Create: `frontend/web/src/pages/LoginPage.tsx`

**Interfaces:** Form with email/password, calls `useAuth().login`, shows error, navigates to /dashboard on success. Visual uses Card + Button + Alert.

- [x] Step 1: Write LoginPage.
- [x] Step 2: Run tsc → PASS.

### Task 2.5: DashboardPage

**Files:**
- Create: `frontend/web/src/pages/DashboardPage.tsx`

**Interfaces:** Uses `getSectorProducts('Bar'|'Cozinha')`, `getPendingReviews`, `getPendingSales`, `getFinanceDashboard` (current month UTC range). Cards: produtos cadastrados, unidades estoque, revisões pendentes, fechamentos pendentes, vendas validadas mês, a receber/a pagar em aberto. Small tables for consumption by sector and pending sales. No invented metrics. Admin-only dashboard (Funcionário redirected? No — dashboard is shared but finance cards only for Admin).

- [x] Step 1: Write DashboardPage with real endpoint data only.
- [x] Step 2: Run tsc → PASS.

### Task 2.6: OperationsPage (mesas e pedidos)

**Files:**
- Create: `frontend/web/src/pages/OperationsPage.tsx`

**Interfaces:** Left column: mesas list (Admin can create/deactivate). Right column: selected table open orders, open order, add Bar product (single stock decrement), add prato (no Cozinha stock), reduce item, close order (→ venda pendente). All via API functions from Task 2.3. operationId for idempotency.

- [x] Step 1: Write OperationsPage.
- [x] Step 2: Run tsc → PASS.

### Task 2.7: StockPage (estoque Bar/Cozinha)

**Files:**
- Create: `frontend/web/src/pages/StockPage.tsx`

**Interfaces:** Sector toggle Bar/Cozinha. Product table with name/category/qty/price. Admin actions: novo produto, editar, + entrada, − retirada (motivo Venda/ConsumoInterno/Perda), inativar. Dialog-based forms.

- [x] Step 1: Write StockPage.
- [x] Step 2: Run tsc → PASS.

### Task 2.8: ApprovalsPage (consumo interno, fechamentos, ajuste)

**Files:**
- Create: `frontend/web/src/pages/ApprovalsPage.tsx`

**Interfaces:** Admin-only. Sector toggle. Lists: consumo interno pendente (aprovar/rejeitar com motivo), consumos rejeitados (ajuste compensatório com delta+justificativa), fechamentos pendentes (validar/devolver com justificativa). Uses `reviewInternalConsumption`, `compensateStock`, `reviewSale`.

- [x] Step 1: Write ApprovalsPage.
- [x] Step 2: Run tsc → PASS.

### Task 2.9: MenuPage (cardápio diário + catálogo)

**Files:**
- Create: `frontend/web/src/pages/MenuPage.tsx`

**Interfaces:** Date input (yyyy-MM-dd). Get daily menu + dishes. Table: prato, preço do dia, ordem, disponibilidade (toggle). Admin: salvar rascunho, publicar, copiar dia, editar/cadastrar prato do catálogo. Non-published menu falls back to catálogo.

- [x] Step 1: Write MenuPage.
- [x] Step 2: Run tsc → PASS.

### Task 2.10: TeamPage (jornada equipe)

**Files:**
- Create: `frontend/web/src/pages/TeamPage.tsx`

**Interfaces:** Admin-only. Date range picker. Table of team shifts: employee, entry/exit, gross/break/net minutes. Correção via `correctWorkShift` with justification. No payroll/overtime metrics.

- [x] Step 1: Write TeamPage.
- [x] Step 2: Run tsc → PASS.

### Task 2.11: FinancePage

**Files:**
- Create: `frontend/web/src/pages/FinancePage.tsx`

**Interfaces:** Admin-only. Contas a receber/pagar list with status badge. Create conta a pagar form (categoria, descrição, valor, vencimento, fornecedor). Registrar pagamento (valor, forma). Estornar pagamento (motivo). Cancelar lançamento (motivo). Dashboard financeiro section with validated/pending/returned sales, competência, caixa, vencidos, saldos abertos, comparison — only real endpoint values. No lucro contábil.

- [x] Step 1: Write FinancePage.
- [x] Step 2: Run tsc → PASS.

### Task 2.12: UsersPage

**Files:**
- Create: `frontend/web/src/pages/UsersPage.tsx`

**Interfaces:** Admin-only. Form email+senha → `createEmployee` (POST /api/accounts/employees). Shows created account. Role Funcionário assigned by API.

- [x] Step 1: Write UsersPage.
- [x] Step 2: Run tsc → PASS.

### Task 2.13: App router

**Files:**
- Modify: `frontend/web/src/App.tsx`

**Interfaces:** `HashRouter` with routes: /login (public), /dashboard, /operacao, /estoque, /aprovacoes, /cardapio, /equipe (all authenticated), /financeiro + /usuarios wrapped in `AdminRoute`. `ProtectedRoute` redirects unauthenticated to /login. `AdminRoute` redirects non-Admin to /dashboard. `Layout` wrapper for all authenticated routes.

- [x] Step 1: Rewrite App.tsx with router + guards.
- [x] Step 2: Run tsc → PASS.
- [x] Step 3: Run `npx.cmd vite build` → PASS.
- [x] Step 4: Run `npx.cmd oxlint` → no errors.

**Etapa 2 checkpoint:** All web pages compile, build, and lint. Navigation works between modules; Admin/Funcionário separation enforced in UI (API still authoritative).

---

## Etapa 3 — Mobile

### Task 3.1: LoginScreen

**Files:**
- Create: `frontend/mobile/src/screens/LoginScreen.tsx`

**Interfaces:** Restore session from SecureStore on mount. Login form → `storeAccessToken` → `onLogin(user)`. Error handling. Visual consistent with web (forest green brand, cream background).

- [x] Step 1: Write LoginScreen.
- [x] Step 2: Run `npx.cmd tsc --noEmit` → PASS.

### Task 3.2: StockScreen

**Files:**
- Create: `frontend/mobile/src/screens/StockScreen.tsx`

**Interfaces:** Sector toggle, product cards with qty/price, Admin actions (novo, editar, entrada, retirada, inativar), consumo interno pendente/rejeitado with aprovar/rejeitar/ajuste. Uses existing api/products.ts functions.

- [x] Step 1: Write StockScreen.
- [x] Step 2: Run tsc → PASS.

### Task 3.3: OrdersScreen

**Files:**
- Create: `frontend/mobile/src/screens/OrdersScreen.tsx`

**Interfaces:** Mesas list, open order, add Bar product (single decrement), add prato (no Cozinha decrement), reduce item, close order → validação Admin. Admin: criar mesa, cadastrar/editar prato. operationId idempotency.

- [x] Step 1: Write OrdersScreen.
- [x] Step 2: Run tsc → PASS.

### Task 3.4: MenuScreen

**Files:**
- Create: `frontend/mobile/src/screens/MenuScreen.tsx`

**Interfaces:** Cardápio do dia (data input), lista itens com disponibilidade toggle, salvar rascunho/publicar/copiar (Admin), catálogo de pratos cadastrar/editar (Admin). Non-published → catálogo fallback.

- [x] Step 1: Write MenuScreen.
- [x] Step 2: Run tsc → PASS.

### Task 3.5: HoursScreen

**Files:**
- Create: `frontend/mobile/src/screens/HoursScreen.tsx`

**Interfaces:** Turno aberto/fechado, registro entrada/saída, intervalos, turnos do mês, fila offline (sincronizar, status, erros). Outbox only for own user.

- [x] Step 1: Write HoursScreen.
- [x] Step 2: Run tsc → PASS.

### Task 3.6: App container with tab bar

**Files:**
- Modify: `frontend/mobile/src/app/index.tsx`

**Interfaces:** Auth container (restore SecureStore session on mount). Bottom tab bar: Estoque, Mesas e pedidos, Cardápio, Registro de horas. Conditional render of screens based on active tab. Sair button with outbox pending check (block logout if unsynced own items). `isAdmin` from user roles.

- [x] Step 1: Rewrite index.tsx as auth + tab container.
- [x] Step 2: Run tsc → PASS.
- [x] Step 3: Run `npx.cmd expo lint` → no errors.

**Etapa 3 checkpoint:** Mobile compiles and lints. Tab navigation works; Funcionário sees no financeiro; offline states preserved.

---

## Fase 5 — Mobile (concluída)

Reescrita das telas em `frontend/mobile/src/screens/` sobre um tema próprio em `src/ui/theme.ts`, componentes compartilhados em `src/ui/components.tsx` e helpers de formato/fuso em `src/ui/format.ts`. A direção visual é a mesma do web: cromo obsidiana, canvas osso, cobre como ação, mono para rótulos e números.

Entregas:

- `app/index.tsx`: shell com barra superior escura (marca, usuário, papel, Sair), conteúdo sem `ScrollView` externo e barra inferior com safe area e indicador de aba ativo. O bloqueio de saída com fila de jornada pendente foi preservado.
- `LoginScreen`: formulário com SecureStore preservado, estados de erro e carregamento; sem restauração duplicada (o shell já restaura a sessão).
- `StockScreen`: setor Bar/Cozinha, visão Produtos/Consumo interno (Admin), nomes de produto nas revisões, diálogos em folha com validação, ajuste compensatório e inativação confirmada.
- `OrdersScreen`: mesas em chips, abertura de pedido, itens com redução idempotente, catálogo do Bar e pratos, fechamento para validação e administração de mesas/pratos.
- `MenuScreen`: data aplicada com validação, rascunho/publicação, disponibilidade do dia, catálogo e cópia de cardápio em folha própria — sem `prompt()` global.
- `HoursScreen`: carga automática do turno e do mês em São Paulo, entrada/saída/intervalos, fila offline com status e sincronização, e mensagem de enfileiramento offline tratada como aviso, não erro.

Verificação: `tsc --noEmit` e `expo lint` passam sem erros. As telas foram renderizadas no Expo web em 390 px de largura, com respostas de API simuladas e um stub temporário de `expo-sqlite` (removido depois), sem overflow horizontal; acessos de Admin e Funcionário foram comparados. Não houve validação em emulador ou aparelho físico, nem contra um backend real autenticado.

## Etapa 4 — Refinamento e validação

### Task 4.1: Responsividade e acessibilidade (web)

**Files:**
- Modify: `frontend/web/src/App.css`, pages as needed.

**Interfaces:** Ensure tables stack on narrow screens, sidebar drawer on mobile, touch targets ≥ 44px, :focus-visible outlines, labels on all inputs, color-not-only state indication.

- [x] Step 1: Audit and fix contrast, focus, labels, narrow-screen layouts.
- [x] Step 2: Run tsc + build + lint → all PASS.

### Task 4.2: Estados vazios / loading / erro em todas telas

**Files:**
- Modify: web pages and mobile screens.

**Interfaces:** Every screen shows loading indicator, empty state with helpful text, and error alert when API fails. No blank screens on failure.

- [x] Step 1: Add/verify empty/loading/error states across all 8 web pages and 5 mobile screens.
- [x] Step 2: Run tsc (web + mobile) → PASS.

### Task 4.3: Verificação final de builds e lint

**Files:** None (verification only).

**Interfaces:** Commands: web `tsc -b`, `vite build`, `oxlint`; mobile `tsc --noEmit`, `expo lint`.

- [x] Step 1: Run all commands. Fix any remaining issues.
- [x] Step 2: Inspect main screens visually in browser (web dev server) — report honestly what was and wasn't inspected on a real device.

**Entrega checklist:** novo navigation, componentes criados, funções preservadas, testes/builds executados, o que falta de API, instruções de execução.

---

## Execution method

Native (single session). Tasks are highly interdependent (shared components → pages → router), so one implementer carrying the full context is cheaper and faster than subagent hand-offs. A final whole-branch review happens at the end.

Please confirm: does this plan capture what you want, and should I proceed with native execution?

---

## Status final

Plano executado por completo nas fases web e mobile, sem alteração de contratos HTTP, regras de negócio, permissões ou cálculos.

Verificação final:

- Web: `npx.cmd tsc -b` e `npx.cmd vite build` sem erros; `npx.cmd oxlint` sem erros (restam apenas avisos pré-existentes de hooks e fast refresh).
- Mobile: `npx.cmd tsc --noEmit` e `npx.cmd expo lint` sem erros nem avisos.
- Validação visual: web em 1200 px e 390 px; mobile renderizado no Expo web em 390 px, com respostas de API simuladas, incluindo fluxos de Admin e Funcionário.

Não realizado neste ambiente: teste em emulador/aparelho físico e teste contra backend real autenticado (não há credenciais padrão; o Admin é criado via `create-admin`).
