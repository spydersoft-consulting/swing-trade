import React, { useEffect, useState } from "react";
import { swingTradeApi } from "../../api/swingTradeApi";
import { toProblem, type ApiProblem } from "../../api/problem";
import type { StrategyComparisonDto } from "../../api/generated/types.gen";
import { ErrorBlock, LoadingBlock } from "../common/QueryState";
import { formatCount, formatMoney, formatPercent, formatR, formatRatio, pnlClass } from "../../utils/format";

const HEADINGS = ["Closed", "Open", "Win rate", "Average R", "Profit factor", "Net P&L", "Plan adherence"];

/** One row per strategy. Nothing is added up across them. */
export const StrategyComparison: React.FC = () => {
  const [rows, setRows] = useState<StrategyComparisonDto[] | null>(null);
  const [problem, setProblem] = useState<ApiProblem | null>(null);

  useEffect(() => {
    swingTradeApi
      .strategyComparison()
      .then(setRows)
      .catch((error: unknown) => setProblem(toProblem(error)));
  }, []);

  return (
    <section className="rounded-xl bg-surface border border-border p-4" aria-label="Strategy comparison">
      <h2 className="text-base font-semibold mb-3">Strategy comparison</h2>
      {problem && <ErrorBlock problem={problem} title="Could not load the comparison" />}
      {!problem && !rows && <LoadingBlock label="Loading the comparison" />}
      {rows && (
        <div className="overflow-x-auto">
          <table className="w-full text-sm" data-testid="strategy-comparison">
            <thead>
              <tr className="text-left text-content-muted">
                <th className="py-1 pr-4 font-medium">Strategy</th>
                {HEADINGS.map((h) => (
                  <th key={h} className="py-1 pr-4 font-medium text-right">
                    {h}
                  </th>
                ))}
              </tr>
            </thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.key} className="border-t border-border">
                  <th scope="row" className="py-1 pr-4 text-left font-normal">
                    {r.key}: {r.name}
                    {r.active ? "" : " (inactive)"}
                  </th>
                  <td className="py-1 pr-4 text-right font-numeric">{formatCount(r.closedTrades)}</td>
                  <td className="py-1 pr-4 text-right font-numeric">{formatCount(r.openTrades)}</td>
                  <td className="py-1 pr-4 text-right font-numeric">{formatPercent(r.winRate)}</td>
                  <td className="py-1 pr-4 text-right font-numeric">{formatR(r.avgR)}</td>
                  <td className="py-1 pr-4 text-right font-numeric">
                    {r.profitFactor === null ? "n/a" : formatRatio(r.profitFactor)}
                  </td>
                  <td className={`py-1 pr-4 text-right font-numeric ${pnlClass(r.netPnl)}`}>{formatMoney(r.netPnl)}</td>
                  <td className="py-1 pr-4 text-right font-numeric">{formatPercent(r.planAdherence)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </section>
  );
};
