import { money, shortDate } from "./TradeSummary";
import type { Bar, Trade } from "./types";

const WIDTH = 600;
const HEIGHT = 240;

/** Daily closes with the 20 and 50 day averages and the trade's entry, stop and target. */
export function LevelsChart({ bars, trade, className = "h-56" }: { bars: Bar[]; trade: Trade; className?: string }) {
  if (bars.length < 2) return <p className="text-muted">No history</p>;

  const levels = [
    { name: "Entry", value: trade.entry, stroke: "stroke-info" },
    { name: "Stop", value: trade.stop, stroke: "stroke-bad" },
    { name: "Target", value: trade.target, stroke: "stroke-good" },
  ];
  const values = [
    ...levels.map((l) => l.value),
    ...bars.flatMap((b) => [b.close, b.ma20, b.ma50].filter((v): v is number => v !== null)),
  ];
  const low = Math.min(...values);
  const high = Math.max(...values);
  const x = (i: number) => (i / (bars.length - 1)) * WIDTH;
  const y = (value: number) => (high === low ? HEIGHT / 2 : 8 + ((high - value) / (high - low)) * (HEIGHT - 16));
  const line = (pick: (bar: Bar) => number | null) =>
    bars
      .map((bar, i) => ({ i, value: pick(bar) }))
      .filter((p) => p.value !== null)
      .map((p) => `${x(p.i)},${y(p.value!)}`)
      .join(" ");

  return (
    <figure>
      <svg
        viewBox={`0 0 ${WIDTH} ${HEIGHT}`}
        preserveAspectRatio="none"
        className={`w-full ${className}`}
        role="img"
        aria-label={`${trade.ticker} closes from ${shortDate(bars[0].date)} to ${shortDate(bars[bars.length - 1].date)}`}
      >
        {levels.map((level) => (
          <line
            key={level.name}
            data-level={level.name}
            x1="0"
            x2={WIDTH}
            y1={y(level.value)}
            y2={y(level.value)}
            className={level.stroke}
            strokeDasharray="6 4"
            vectorEffect="non-scaling-stroke"
          />
        ))}
        <polyline points={line((b) => b.ma50)} fill="none" stroke="currentColor" opacity="0.25" vectorEffect="non-scaling-stroke" />
        <polyline points={line((b) => b.ma20)} fill="none" stroke="currentColor" opacity="0.5" vectorEffect="non-scaling-stroke" />
        <polyline
          points={line((b) => b.close)}
          fill="none"
          className="stroke-chart"
          strokeWidth="2"
          strokeLinejoin="round"
          vectorEffect="non-scaling-stroke"
        />
      </svg>
      <figcaption className="flex justify-between text-sm text-muted">
        <span>
          {shortDate(bars[0].date)} to {shortDate(bars[bars.length - 1].date)}
        </span>
        <span>
          {money(low)} to {money(high)} · close, MA20, MA50 (faintest)
        </span>
      </figcaption>
    </figure>
  );
}
