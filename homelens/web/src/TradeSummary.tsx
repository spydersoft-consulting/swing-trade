import { formatMoney } from "@spydersoft/homelens-sdk/format";
import type { Trade } from "./types";

export const money = (value: number) => formatMoney(value, "USD");

const signed = (value: number, digits = 1) => `${value > 0 ? "+" : ""}${value.toFixed(digits)}`;

/** A date without a time, read as local so it does not shift a day. */
export const shortDate = (date: string) =>
  new Date(`${date}T00:00:00`).toLocaleDateString(undefined, { month: "short", day: "numeric" });

function Level({ name, price, distance, tone }: { name: string; price: number; distance: number | null; tone?: string }) {
  return (
    <span>
      <span className="text-muted">{name} </span>
      <span className={tone}>{money(price)}</span>
      {distance !== null && <span className="text-muted"> ({signed(distance)}%)</span>}
    </span>
  );
}

/** One trade: its last close against its levels. */
export function TradeSummary({ trade }: { trade: Trade }) {
  const stopped = trade.last !== null && trade.last <= trade.stop;
  const reached = trade.last !== null && trade.last >= trade.target;
  const amounts = [
    trade.shares !== null && `${trade.shares} sh`,
    trade.position !== null && `position ${money(trade.position)}`,
    trade.risk !== null && `risk ${money(trade.risk)}`,
    trade.gain !== null && `P&L ${money(trade.gain)}`,
  ].filter(Boolean);

  return (
    <span className="block">
      <span className="flex items-baseline justify-between gap-4">
        <span className="min-w-0 truncate">
          <span className="text-2xl">{trade.ticker}</span>
          <span className="ml-2 text-base text-muted">
            {trade.status} · {trade.setup}
            {trade.signal && ` · ${trade.signal}`}
          </span>
        </span>
        <span className="shrink-0 text-right">
          <span className="text-2xl">{trade.last === null ? "–" : money(trade.last)}</span>
          {trade.changePercent !== null && (
            <span className={`ml-2 text-base ${trade.changePercent < 0 ? "text-bad" : "text-good"}`}>
              {signed(trade.changePercent)}%
            </span>
          )}
        </span>
      </span>
      <span className="flex flex-wrap gap-x-4 text-base tabular-nums">
        <Level name="Entry" price={trade.entry} distance={null} />
        <Level name="Stop" price={trade.stop} distance={trade.toStopPercent} tone={stopped ? "text-bad" : undefined} />
        <Level name="Target" price={trade.target} distance={trade.toTargetPercent} tone={reached ? "text-good" : undefined} />
        {trade.r !== null && <span className={trade.r < 0 ? "text-bad" : "text-good"}>{signed(trade.r, 2)}R</span>}
      </span>
      {amounts.length > 0 && <span className="block text-base text-muted">{amounts.join(" · ")}</span>}
      {trade.asOf && (
        <span className={`block text-sm ${trade.stale ? "text-warn" : "text-muted"}`}>
          Close {shortDate(trade.asOf)}
          {trade.stale && " (stale)"}
        </span>
      )}
    </span>
  );
}
