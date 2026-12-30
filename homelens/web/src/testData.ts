// Made-up tickers and prices, for the tests and the harness.
import type { Bar, SwingTradeData, Trade } from "./types";

const bars = (from: number): Bar[] =>
  Array.from({ length: 120 }, (_, i) => {
    const close = Math.round((from + i * 0.08 + Math.sin(i / 7) * 3) * 100) / 100;
    return {
      date: new Date(Date.UTC(2026, 0, i + 1)).toISOString().slice(0, 10),
      close,
      ma20: i < 19 ? null : close - 1,
      ma50: i < 49 ? null : close - 2,
    };
  });

export const openTrade: Trade = {
  id: 1,
  ticker: "AAA",
  status: "Open",
  setup: "Pullback",
  openDate: "2026-04-01",
  entry: 104,
  stop: 98,
  target: 120,
  rewardRisk: 2.67,
  last: 110,
  asOf: "2026-04-30",
  change: 1.1,
  changePercent: 1.01,
  fromEntryPercent: 5.77,
  toStopPercent: -10.91,
  toTargetPercent: 9.09,
  r: 1,
  signal: "Watch",
  stale: false,
  shares: null,
  position: null,
  risk: null,
  gain: null,
};

export const plannedTrade: Trade = {
  ...openTrade,
  id: 2,
  ticker: "BBB",
  status: "Planned",
  setup: "Breakout",
  openDate: null,
  entry: 52,
  stop: 48,
  target: 60,
  last: 50,
  change: -0.4,
  changePercent: -0.79,
  toStopPercent: -4,
  toTargetPercent: 20,
  r: null,
  signal: null,
  stale: true,
};

export const data: SwingTradeData = {
  trades: [openTrade, plannedTrade],
  series: { AAA: bars(100), BBB: bars(45) },
  holdings: {
    rows: [
      { ticker: "AAA", cash: false, weight: 62.5, price: 101.25, changePercent: 1.01, asOf: "2026-04-30", atClose: true, value: null, gain: null },
      { ticker: "FND", cash: false, weight: 30, price: 45.5, changePercent: null, asOf: "2026-04-15", atClose: false, value: null, gain: null },
      { ticker: "MMF", cash: true, weight: 7.5, price: null, changePercent: null, asOf: "2026-04-15", atClose: false, value: null, gain: null },
    ],
    value: null,
    gain: null,
    problem: null,
  },
  problems: [],
  watchlist: [
    { ticker: "CCC", last: 41.2, percentVsMa20: 0.6, trend: "Uptrend", signal: "Pullback candidate", asOf: "2026-04-30", stale: false },
    { ticker: "AAA", last: 110, percentVsMa20: -2.4, trend: "Mixed", signal: "Watch", asOf: "2026-04-15", stale: true },
    { ticker: "NEW", last: null, percentVsMa20: null, trend: "Insufficient data", signal: "Insufficient data", asOf: null, stale: true },
  ],
};
