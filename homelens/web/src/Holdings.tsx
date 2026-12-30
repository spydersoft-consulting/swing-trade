import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Note, Panel } from "@spydersoft/homelens-sdk/ui";
import "./styles.css";
import { money, shortDate } from "./TradeSummary";
import type { Holding, Options, SwingTradeData } from "./types";

type Props = Pick<WidgetProps<SwingTradeData, Options>, "data">;

const tone = (value: number) => (value < 0 ? "text-bad" : "text-good");
const signed = (value: number) => `${value > 0 ? "+" : ""}${value.toFixed(1)}%`;
const gain = (value: number) => `${value > 0 ? "+" : ""}${money(value)}`;

/** Every symbol held, largest first. */
export default function Holdings({ data }: Props) {
  if (!data) return null;

  const holdings = data.holdings;
  if (!holdings || holdings.rows.length === 0) {
    return (
      <Panel>
        <Note tone={holdings?.problem ? "warn" : undefined}>{holdings?.problem ?? "No holdings yet"}</Note>
      </Panel>
    );
  }

  return (
    <Panel className="space-y-3">
      {holdings.value !== null && (
        <span className="flex items-baseline justify-between gap-4 tabular-nums">
          <span className="text-2xl">{money(holdings.value)}</span>
          {holdings.gain !== null && <span className={tone(holdings.gain)}>{gain(holdings.gain)}</span>}
        </span>
      )}
      <ul className="space-y-2 tabular-nums">
        {holdings.rows.map((row) => (
          <Row key={`${row.ticker}-${row.cash}`} row={row} />
        ))}
      </ul>
    </Panel>
  );
}

function Row({ row }: { row: Holding }) {
  return (
    <li className="flex items-baseline justify-between gap-4">
      <span className="min-w-0 truncate">
        <span className="text-2xl">{row.cash ? "Cash" : row.ticker}</span>
        {row.price !== null && <span className="ml-2 text-base">{money(row.price)}</span>}
        {!row.cash && !row.atClose && <span className="ml-2 text-sm text-muted">file {shortDate(row.asOf)}</span>}
      </span>
      <span className="flex shrink-0 items-baseline gap-4">
        {row.value !== null && <span className="text-base text-muted">{money(row.value)}</span>}
        {row.gain !== null && <span className={`text-base ${tone(row.gain)}`}>{gain(row.gain)}</span>}
        <span className={`text-base ${row.changePercent === null ? "text-muted" : tone(row.changePercent)}`}>
          {row.changePercent === null ? "–" : signed(row.changePercent)}
        </span>
        <span className="w-16 text-right text-2xl">{row.weight.toFixed(1)}%</span>
      </span>
    </li>
  );
}
