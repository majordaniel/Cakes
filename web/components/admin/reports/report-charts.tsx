import type { ReportRow } from "@/lib/api/reports";

const moneyKeys = /sales|revenue|expense|refund|balance|tax|value|pnl/i;
const number = (value: number) => new Intl.NumberFormat("en-NG", { maximumFractionDigits: 2 }).format(value);

export function ReportChart({ rows, currency = "NGN" }: { rows: ReportRow[]; currency?: string }) {
  const visible = rows.slice(0, 10);
  const max = Math.max(1, ...visible.map(row => Math.abs(row.value)));
  if (!visible.length) return <div className="rounded-xl border border-dashed p-6 text-sm text-muted-foreground">No chart data for this period.</div>;
  return <div className="grid gap-3" role="img" aria-label="Report values shown as horizontal bars">
    {visible.map(row => <div key={row.key} className="grid grid-cols-[minmax(6rem,10rem)_1fr_auto] items-center gap-3 text-sm">
      <span className="truncate" title={row.label ?? row.key}>{row.label ?? row.key}</span>
      <span className="h-3 overflow-hidden rounded-full bg-muted"><span className="block h-full rounded-full bg-primary" style={{ width: `${Math.max(2, Math.abs(row.value) / max * 100)}%` }} /></span>
      <strong className="min-w-24 text-right">{moneyKeys.test(row.key + (row.label ?? "")) ? `${currency} ${number(row.value)}` : number(row.value)}</strong>
    </div>)}
  </div>;
}

export function ReportTable({ rows, currency = "NGN" }: { rows: ReportRow[]; currency?: string }) {
  return <div className="overflow-x-auto rounded-xl border"><table className="w-full min-w-[34rem] text-left text-sm">
    <thead className="bg-muted/60 text-xs uppercase tracking-wide text-muted-foreground"><tr><th className="px-4 py-3">Item</th><th className="px-4 py-3 text-right">Value</th><th className="px-4 py-3 text-right">Count</th><th className="px-4 py-3">Details</th></tr></thead>
    <tbody className="divide-y">{rows.map(row => <tr key={row.key}><th scope="row" className="px-4 py-3 font-medium">{row.label ?? row.key}</th><td className="px-4 py-3 text-right tabular-nums">{moneyKeys.test(row.key + (row.label ?? "")) ? `${currency} ` : ""}{number(row.value)}</td><td className="px-4 py-3 text-right tabular-nums">{number(row.count)}</td><td className="px-4 py-3 text-muted-foreground">{row.detail ?? (row.secondaryValue === undefined || row.secondaryValue === null ? "—" : number(row.secondaryValue))}</td></tr>)}
      {!rows.length && <tr><td colSpan={4} className="px-4 py-8 text-center text-muted-foreground">No rows match these filters.</td></tr>}
    </tbody>
  </table></div>;
}
