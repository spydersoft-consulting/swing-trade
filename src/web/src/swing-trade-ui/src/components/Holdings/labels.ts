import type { Broker, HoldingAccountType, LotOrigin } from "../../api/generated/types.gen";

export const BROKER_LABELS: Record<Broker, string> = {
  Fidelity: "Fidelity",
  ETrade: "E*TRADE",
  EmployeePlan: "Employee stock plan",
};

export const TYPE_LABELS: Record<HoldingAccountType, string> = {
  Taxable: "Taxable",
  Ira: "IRA",
  Roth: "Roth",
  Retirement401k: "401k",
  StockPlan: "Stock plan",
  Other: "Other",
};

export const ORIGIN_LABELS: Record<LotOrigin, string> = {
  Unknown: "Unknown",
  Vest: "Vest",
  Espp: "ESPP",
  Purchase: "Purchase",
  DividendReinvestment: "Dividend reinvestment",
};

export const gainTone = (gain: number): "good" | "bad" | "neutral" => {
  if (gain === 0) return "neutral";
  return gain > 0 ? "good" : "bad";
};

const quantity = new Intl.NumberFormat("en-US", { maximumFractionDigits: 6 });
export const formatQuantity = (value: number | null): string => (value === null ? "" : quantity.format(value));
