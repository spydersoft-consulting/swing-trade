import type { WidgetProps } from "@spydersoft/homelens-sdk";
import { Note, Panel } from "@spydersoft/homelens-sdk/ui";
import { useState } from "react";
import { LevelsChart } from "./LevelsChart";
import "./styles.css";
import { TradeSummary } from "./TradeSummary";
import type { Options, SwingTradeData } from "./types";

type Props = Pick<WidgetProps<SwingTradeData, Options>, "data" | "interactive" | "settings">;

const EMPTY = { all: "No planned or open trades", open: "No open trades", planned: "No planned trades" };

export default function Trades({ data, interactive, settings }: Props) {
  const [openId, setOpenId] = useState<number>();
  if (!data) return null;

  const show = settings.show ?? "all";
  const trades = data.trades.filter((t) => show === "all" || t.status.toLowerCase() === show);
  const selected = interactive ? trades.find((t) => t.id === openId) : undefined;

  if (selected) {
    return (
      <Panel className="space-y-3">
        <button className="block w-full text-left" aria-label="Back to all trades" onClick={() => setOpenId(undefined)}>
          <TradeSummary trade={selected} />
        </button>
        <LevelsChart bars={data.series[selected.ticker] ?? []} trade={selected} />
      </Panel>
    );
  }

  return (
    <Panel className="space-y-3">
      {trades.length === 0 && <Note>{EMPTY[show]}</Note>}
      <ul className="space-y-4">
        {trades.map((trade) => (
          <li key={trade.id}>
            {interactive ? (
              <button className="block w-full text-left" onClick={() => setOpenId(trade.id)}>
                <TradeSummary trade={trade} />
              </button>
            ) : (
              <TradeSummary trade={trade} />
            )}
          </li>
        ))}
      </ul>
      {data.problems.map((problem) => (
        <Note key={problem} tone="warn">
          {problem}
        </Note>
      ))}
    </Panel>
  );
}
