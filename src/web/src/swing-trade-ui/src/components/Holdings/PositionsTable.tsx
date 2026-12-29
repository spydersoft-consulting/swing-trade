import React, { useState } from "react";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faChevronDown, faChevronRight } from "@fortawesome/free-solid-svg-icons";
import { formatQuantity, ORIGIN_LABELS } from "./labels";
import type { PositionDto } from "../../api/generated/types.gen";
import { formatDate, formatMoney, pnlClass } from "../../utils/format";

const head = "border-b border-border-strong bg-surface-muted px-3 py-2 font-semibold whitespace-nowrap";
const cell = "border-b border-border px-3 py-2 whitespace-nowrap";
const number = `${cell} text-right font-numeric`;

export const PositionsTable: React.FC<{ account: string; positions: PositionDto[] }> = ({ account, positions }) => {
  const [expanded, setExpanded] = useState<string[]>([]);
  const toggle = (ticker: string) =>
    setExpanded(expanded.includes(ticker) ? expanded.filter((t) => t !== ticker) : [...expanded, ticker]);

  return (
    <div className="w-full overflow-x-auto mt-3">
      <table className="w-full border-collapse text-left text-sm" aria-label={`${account} positions`}>
        <thead>
          <tr>
            <th className={head}>Symbol</th>
            <th className={`${head} text-right`}>Shares</th>
            <th className={`${head} text-right`}>Price</th>
            <th className={`${head} text-right`}>Value</th>
            <th className={`${head} text-right`}>Cost basis</th>
            <th className={`${head} text-right`}>Gain</th>
          </tr>
        </thead>
        <tbody>
          {positions.map((p) => {
            const open = expanded.includes(p.ticker);
            return (
              <React.Fragment key={p.ticker}>
                <tr>
                  <th scope="row" className={`${cell} font-normal`}>
                    {p.lots.length > 0 ? (
                      <button
                        type="button"
                        aria-expanded={open}
                        aria-label={`${p.ticker} lots`}
                        onClick={() => toggle(p.ticker)}
                        className="inline-flex items-center gap-2 bg-transparent border-0 p-0 cursor-pointer font-semibold text-content"
                      >
                        <FontAwesomeIcon icon={open ? faChevronDown : faChevronRight} aria-hidden="true" />
                        {p.ticker}
                      </button>
                    ) : (
                      <span className="font-semibold">{p.ticker}</span>
                    )}
                    {p.description !== p.ticker && (
                      <span className="block text-meta text-content-muted whitespace-normal">{p.description}</span>
                    )}
                  </th>
                  <td className={number}>{formatQuantity(p.quantity)}</td>
                  <td className={number}>
                    {p.kind === "Cash" ? "" : formatMoney(p.price)}
                    {p.kind !== "Cash" && (
                      <span className="block text-meta text-content-muted">
                        {p.atClose ? "close" : "from file"} {formatDate(p.priceDate)}
                      </span>
                    )}
                  </td>
                  <td className={number}>{formatMoney(p.value)}</td>
                  <td className={number}>{p.kind === "Cash" ? "" : formatMoney(p.costBasis)}</td>
                  <td className={`${number} ${pnlClass(p.gain)}`}>{p.kind === "Cash" ? "" : formatMoney(p.gain)}</td>
                </tr>
                {open && (
                  <tr>
                    <td colSpan={6} className="border-b border-border bg-surface-muted px-3 py-2">
                      <table className="w-full border-collapse text-sm" aria-label={`${p.ticker} tax lots`}>
                        <thead>
                          <tr className="text-content-muted">
                            <th className="px-2 py-1 text-left font-medium">Acquired</th>
                            <th className="px-2 py-1 text-left font-medium">Source</th>
                            <th className="px-2 py-1 text-left font-medium">Term</th>
                            <th className="px-2 py-1 text-right font-medium">Shares</th>
                            <th className="px-2 py-1 text-right font-medium">Value</th>
                            <th className="px-2 py-1 text-right font-medium">Cost basis</th>
                            <th className="px-2 py-1 text-right font-medium">Gain</th>
                          </tr>
                        </thead>
                        <tbody>
                          {p.lots.map((lot, i) => (
                            <tr key={`${lot.acquired}-${i}`}>
                              <td className="px-2 py-1 whitespace-nowrap">{formatDate(lot.acquired)}</td>
                              <td className="px-2 py-1">{ORIGIN_LABELS[lot.origin]}</td>
                              <td className="px-2 py-1">{lot.term} term</td>
                              <td className="px-2 py-1 text-right font-numeric">{formatQuantity(lot.quantity)}</td>
                              <td className="px-2 py-1 text-right font-numeric">{formatMoney(lot.value)}</td>
                              <td className="px-2 py-1 text-right font-numeric">{formatMoney(lot.costBasis)}</td>
                              <td className={`px-2 py-1 text-right font-numeric ${pnlClass(lot.gain)}`}>
                                {formatMoney(lot.gain)}
                              </td>
                            </tr>
                          ))}
                        </tbody>
                      </table>
                    </td>
                  </tr>
                )}
              </React.Fragment>
            );
          })}
        </tbody>
      </table>
    </div>
  );
};
