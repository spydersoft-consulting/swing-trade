import React, { useState } from "react";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faPlus } from "@fortawesome/free-solid-svg-icons";
import type { StrategyDto } from "../../api/generated/types.gen";
import { Button } from "../ui/Button";
import { useStrategies } from "../common/useStrategies";
import { useAuth } from "../../context";
import { formatMoney } from "../../utils/format";
import { StrategyDialog } from "./StrategyDialog";

const targetText = (s: StrategyDto) =>
  s.targetRMultiple === null ? `${s.targetLookback}-bar high close` : `${s.targetRMultiple}R`;

export const StrategiesSection: React.FC = () => {
  const { canAdmin } = useAuth();
  const { strategies } = useStrategies();
  // undefined: closed. null: a new strategy.
  const [editing, setEditing] = useState<StrategyDto | null | undefined>(undefined);

  return (
    <section className="rounded-xl bg-surface border border-border p-4" aria-label="Strategies">
      <div className="flex items-start justify-between gap-3 mb-2">
        <div>
          <h2 className="text-base font-semibold">Strategies</h2>
          <p className="text-meta text-content-muted">
            Each has its own stop and target rule, limits, capital and results. Strategies are deactivated, not deleted.
          </p>
        </div>
        {canAdmin && (
          <Button
            type="button"
            label="Add strategy"
            className="shrink-0 whitespace-nowrap"
            size="sm"
            icon={<FontAwesomeIcon icon={faPlus} />}
            onClick={() => setEditing(null)}
          />
        )}
      </div>
      <ul className="m-0 p-0 list-none">
        {strategies.map((s) => (
          <li key={s.key} className="flex items-center justify-between gap-3 border-t border-border py-2">
            <div className="min-w-0 text-sm">
              <div className="font-semibold">
                {s.key}: {s.name}
                {s.isDefault ? " (default)" : ""}
                {s.active ? "" : " (inactive)"}
              </div>
              <div className="text-meta text-content-muted">
                Stop {s.stopLookback}-bar low close, target {targetText(s)}. Capital {formatMoney(s.startingCapital)},{" "}
                {s.maxOpenPositions === null ? "no position limit" : `max ${s.maxOpenPositions} open`}, cash{" "}
                {s.enforceCash ? "enforced" : "not enforced"}.
              </div>
            </div>
            {canAdmin && (
              <Button
                type="button"
                label="Edit"
                size="sm"
                variant="text"
                aria-label={`Edit strategy ${s.key}`}
                onClick={() => setEditing(s)}
              />
            )}
          </li>
        ))}
      </ul>
      {editing !== undefined && <StrategyDialog strategy={editing} onClose={() => setEditing(undefined)} />}
    </section>
  );
};
