import { type ReactNode } from 'react'

export interface PageHeaderProps {
  eyebrow?: string
  title: string
  intro?: string
  actions?: ReactNode
}

export function PageHeader({
  eyebrow,
  title,
  intro,
  actions,
}: PageHeaderProps) {
  return (
    <div className="page-heading">
      <div className="page-heading-copy">
        {eyebrow && <p className="eyebrow">{eyebrow}</p>}
        <h1>{title}</h1>
        {intro && <p className="page-intro">{intro}</p>}
      </div>
      {actions && <div className="page-heading-actions">{actions}</div>}
    </div>
  )
}
