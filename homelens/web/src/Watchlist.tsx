import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Note, Panel } from "@spydersoft/homelens-sdk/ui";
import "./styles.css";
import { money, shortDate } from "./TradeSummary";
import type { Options, SwingTradeData, WatchlistItem } from "./types";

type Props = Pick<WidgetProps<SwingTradeData, Options>, "data">;

/** Every watched ticker, in Swing Trade's order: pullback candidates first. */
export default function Watchlist({ data }: Props) {
  if (!data) return null;

  return (
    <Panel>
      {data.watchlist.length === 0 && <Note>Nothing on the watchlist</Note>}
      <ul className="space-y-2 tabular-nums">
        {data.watchlist.map((item) => (
          <Row key={item.ticker} item={item} />
        ))}
      </ul>
    </Panel>
  );
}

function Row({ item }: { item: WatchlistItem }) {
  const candidate = item.signal === "Pullback candidate";
  const versus = item.percentVsMa20;

  return (
    <li>
      <span className="flex items-baseline justify-between gap-4">
        <span className="min-w-0 truncate text-2xl">{item.ticker}</span>
        <span className="shrink-0 text-2xl">{item.last === null ? "–" : money(item.last)}</span>
      </span>
      <span className="flex flex-wrap items-baseline justify-between gap-x-4 text-base">
        <span className={candidate ? "text-good" : "text-muted"}>{[item.signal, item.trend].filter(Boolean).join(" · ")}</span>
        {versus !== null && (
          <span className="text-muted">
            {versus > 0 ? "+" : ""}
            {versus.toFixed(1)}% vs MA20
          </span>
        )}
      </span>
      {item.stale && item.asOf && <span className="block text-sm text-warn">Close {shortDate(item.asOf)} (stale)</span>}
    </li>
  );
}
