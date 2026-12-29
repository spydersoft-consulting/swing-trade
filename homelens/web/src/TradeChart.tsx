import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Note, Panel } from "@spydersoft/homelens-sdk/ui";
import { LevelsChart } from "./LevelsChart";
import "./styles.css";
import { TradeSummary } from "./TradeSummary";
import type { Options, SwingTradeData } from "./types";

type Props = Pick<WidgetProps<SwingTradeData, Options>, "data" | "settings">;

/** One trade's chart, for a screen nobody touches. */
export default function TradeChart({ data, settings }: Props) {
  if (!data) return null;

  const ticker = settings.ticker?.trim().toUpperCase();
  // Open trades come first, so without a ticker this is the first open one.
  const trade = ticker ? data.trades.find((t) => t.ticker.toUpperCase() === ticker) : data.trades[0];

  if (!trade) {
    return (
      <Panel>
        <Note>{ticker ? `No planned or open trade for ${ticker}` : "No planned or open trades"}</Note>
      </Panel>
    );
  }

  return (
    <Panel className="space-y-3">
      <TradeSummary trade={trade} />
      <LevelsChart bars={data.series[trade.ticker] ?? []} trade={trade} />
    </Panel>
  );
}
