/**
 * Rotas cujo conteúdo a API restringe ao papel Admin.
 *
 * A API continua sendo a autoridade; isto só evita que a interface ofereça
 * uma tela que terminaria em 403.
 */
export const ADMIN_ONLY_ROUTES = [
  '/aprovacoes',
  '/equipe',
  '/financeiro',
  '/usuarios',
] as const

export function isAdminOnlyPath(pathname: string): boolean {
  return ADMIN_ONLY_ROUTES.some(
    (route) => pathname === route || pathname.startsWith(`${route}/`),
  )
}

export function canAccessRoute(isAdmin: boolean, pathname: string): boolean {
  return isAdmin || !isAdminOnlyPath(pathname)
}
