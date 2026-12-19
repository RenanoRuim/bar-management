import { type ReactNode } from 'react'
import { cx } from '../lib/cx'

export interface StatCardProps {
  label: string
  value: ReactNode
  tone?: 'forest' | 'amber' | 'success' | 'danger' | 'ink'
  meta?: ReactNode
}

export function StatCard({ label, value, tone = 'forest', meta }: StatCardProps) {
  return (
    <div className={cx('stat', `tone-${tone}`)}>
      <div className="value">{value}</div>
      <div className="label">{label}</div>
      {meta && <div className="stat-meta">{meta}</div>}
    </div>
  )
}
