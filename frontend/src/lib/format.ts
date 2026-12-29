const money = new Intl.NumberFormat('pl-PL', { style: 'currency', currency: 'PLN', useGrouping: 'always' })
const percent = new Intl.NumberFormat('pl-PL', { style: 'percent', maximumFractionDigits: 1 })

export const formatMoney = (amount: number) => money.format(amount)
export const formatPercent = (share: number) => percent.format(share)

/** '1 wydatek', '2 wydatki', '5 wydatków'. */
export function countExpenses(count: number): string {
  const few = count % 10 >= 2 && count % 10 <= 4 && !(count % 100 >= 12 && count % 100 <= 14)
  return `${count} ${count === 1 ? 'wydatek' : few ? 'wydatki' : 'wydatków'}`
}

/** Black or white, whichever is easier to read on the given background. */
export function textColorOn(background: string): string {
  const [r, g, b] = [1, 3, 5].map(i => {
    const c = parseInt(background.slice(i, i + 2), 16) / 255
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4
  })
  const luminance = 0.2126 * r + 0.7152 * g + 0.0722 * b
  return luminance > 0.197 ? '#1f1216' : '#ffffff'
}
