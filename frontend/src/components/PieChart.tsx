import { useState } from 'react'
import type { Slice } from '../lib/filters'
import { formatMoney, formatPercent, textColorOn } from '../lib/format'

export type PieUnit = 'percent' | 'money'

const RADIUS = 100
// Smaller slices have no room for a label. Their values are in the legend and the tooltip.
const MIN_LABEL_SHARE = { percent: 0.06, money: 0.1 }

const pointAt = (turn: number, radius: number) => {
  const angle = turn * 2 * Math.PI - Math.PI / 2
  return [radius * Math.cos(angle), radius * Math.sin(angle)]
}

function slicePath(start: number, share: number) {
  // An arc cannot start and end at the same point, so a full circle needs two halves.
  if (share > 0.9999) return `M0 ${-RADIUS}A${RADIUS} ${RADIUS} 0 1 1 0 ${RADIUS}A${RADIUS} ${RADIUS} 0 1 1 0 ${-RADIUS}Z`
  const [x1, y1] = pointAt(start, RADIUS)
  const [x2, y2] = pointAt(start + share, RADIUS)
  return `M0 0L${x1} ${y1}A${RADIUS} ${RADIUS} 0 ${share > 0.5 ? 1 : 0} 1 ${x2} ${y2}Z`
}

export function PieChart({ slices, unit }: { slices: Slice[]; unit: PieUnit }) {
  const [active, setActive] = useState<{ id: number; x: number; y: number } | null>(null)
  const visible = slices.filter(s => s.share > 0)
  const format = (s: Slice) => (unit === 'percent' ? formatPercent(s.share) : formatMoney(s.total))
  const activeSlice = visible.find(s => s.id === active?.id)

  let turn = 0
  const drawn = visible.map(slice => {
    const start = turn
    turn += slice.share
    return { slice, path: slicePath(start, slice.share), label: pointAt(start + slice.share / 2, slice.share > 0.9999 ? 0 : RADIUS * 0.64) }
  })

  return (
    <div className="pie">
      <svg viewBox="-106 -106 212 212" role="group" aria-label="Udział kategorii w wydatkach" onPointerLeave={() => setActive(null)}>
        {drawn.map(({ slice, path }) => (
          <path key={slice.id} d={path} fill={slice.color} tabIndex={0} role="img"
            className={activeSlice && activeSlice.id !== slice.id ? 'dimmed' : ''}
            aria-label={`${slice.name}: ${formatMoney(slice.total)}, ${formatPercent(slice.share)}`}
            onPointerMove={e => setActive({ id: slice.id, x: e.clientX, y: e.clientY })}
            onFocus={e => {
              const box = e.currentTarget.getBoundingClientRect()
              setActive({ id: slice.id, x: box.x + box.width / 2, y: box.y + box.height / 2 })
            }}
            onBlur={() => setActive(null)} />
        ))}
        {drawn.filter(d => d.slice.share >= MIN_LABEL_SHARE[unit]).map(({ slice, label }) => (
          <text key={slice.id} x={label[0]} y={label[1]} fill={textColorOn(slice.color)}>{format(slice)}</text>
        ))}
      </svg>
      {active && activeSlice && (
        <div className="tooltip" style={{ left: active.x, top: active.y }}>
          <strong>{formatMoney(activeSlice.total)}</strong> ({formatPercent(activeSlice.share)})
          <div><i style={{ background: activeSlice.color }} />{activeSlice.name}</div>
        </div>
      )}
    </div>
  )
}
