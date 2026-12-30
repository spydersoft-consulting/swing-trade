export interface Trade {
  id: number;
  ticker: string;
  status: "Open" | "Planned";
  setup: string;
  openDate: string | null;
  entry: number;
  stop: number;
  target: number;
  rewardRisk: number;
  last: number | null;
  asOf: string | null;
  change: number | null;
  changePercent: number | null;
  fromEntryPercent: number | null;
  toStopPercent: number | null;
  toTargetPercent: number | null;
  r: number | null;
  signal: string | null;
  stale: boolean;
  shares: number | null;
  position: number | null;
  risk: number | null;
  gain: number | null;
}

export interface Bar {
  date: string;
  close: number;
  ma20: number | null;
  ma50: number | null;
}

export interface SwingTradeData {
  trades: Trade[];
  series: Record<string, Bar[]>;
  problems: string[];
  holdings: Holdings | null;
  watchlist: WatchlistItem[];
}

export interface WatchlistItem {
  ticker: string;
  last: number | null;
  percentVsMa20: number | null;
  trend: string | null;
  signal: string | null;
  asOf: string | null;
  stale: boolean;
}

export interface Holding {
  ticker: string;
  cash: boolean;
  weight: number;
  price: number | null;
  changePercent: number | null;
  asOf: string;
  atClose: boolean;
  value: number | null;
  gain: number | null;
}

export interface Holdings {
  rows: Holding[];
  value: number | null;
  gain: number | null;
  problem: string | null;
}

export interface Options {
  show?: "all" | "open" | "planned";
  ticker?: string | null;
}
