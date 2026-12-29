import React from "react";
import type { StrategyDto } from "../../api/generated/types.gen";
import { SelectField } from "./Fields";

interface Props {
  id: string;
  strategies: readonly StrategyDto[];
  value: string;
  onChange: (key: string) => void;
  /** Adds a first choice with an empty value, such as "All strategies". */
  emptyLabel?: string;
  error?: string;
}

export const StrategySelect: React.FC<Props> = ({ id, strategies, value, onChange, emptyLabel, error }) => {
  const options = strategies.map((s) => ({
    value: s.key,
    label: `${s.key}: ${s.name}${s.active ? "" : " (inactive)"}`,
  }));
  if (emptyLabel !== undefined || options.length === 0)
    options.unshift({ value: "", label: emptyLabel ?? "Default strategy" });
  return <SelectField id={id} label="Strategy" value={value} options={options} onChange={onChange} error={error} />;
};
