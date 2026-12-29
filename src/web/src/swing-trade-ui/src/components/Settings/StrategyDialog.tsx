import React, { useState } from "react";
import type { StrategyDto } from "../../api/generated/types.gen";
import { Modal } from "../ui/Modal";
import { Button } from "../ui/Button";
import { SelectField, TextAreaField, TextField } from "../common/Fields";
import { InlineMessage } from "../common/QueryState";
import { useToast } from "../../context";
import { useAppDispatch } from "../../store/hooks";
import { saveStrategy } from "../../store/slices/strategiesSlice";
import { parseDecimal } from "../../utils/decimal";

const TARGET_RULES = [
  { value: "lookback", label: "Highest close in a lookback" },
  { value: "multiple", label: "Multiple of the risk (R)" },
] as const;

const textOf = (n: number | null | undefined, fallback = "") =>
  n === undefined ? fallback : n === null ? "" : String(n);

const Check: React.FC<{ label: string; checked: boolean; onChange: (v: boolean) => void; disabled?: boolean }> = ({
  label,
  checked,
  onChange,
  disabled,
}) => (
  <label className="flex items-center gap-2 text-sm">
    <input type="checkbox" checked={checked} disabled={disabled} onChange={(e) => onChange(e.target.checked)} />
    {label}
  </label>
);

export const StrategyDialog: React.FC<{ strategy: StrategyDto | null; onClose: () => void }> = ({
  strategy,
  onClose,
}) => {
  const dispatch = useAppDispatch();
  const toast = useToast();
  const [key, setKey] = useState(strategy?.key ?? "");
  const [name, setName] = useState(strategy?.name ?? "");
  const [description, setDescription] = useState(strategy?.description ?? "");
  const [active, setActive] = useState(strategy?.active ?? true);
  const [isDefault, setIsDefault] = useState(strategy?.isDefault ?? false);
  const [maxOpen, setMaxOpen] = useState(textOf(strategy?.maxOpenPositions));
  const [enforceCash, setEnforceCash] = useState(strategy?.enforceCash ?? false);
  const [capital, setCapital] = useState(textOf(strategy?.startingCapital, "2000"));
  const [stopLookback, setStopLookback] = useState(textOf(strategy?.stopLookback, "20"));
  const [rule, setRule] = useState<"lookback" | "multiple">(strategy?.targetRMultiple ? "multiple" : "lookback");
  const [targetLookback, setTargetLookback] = useState(textOf(strategy?.targetLookback ?? undefined, "20"));
  const [multiple, setMultiple] = useState(textOf(strategy?.targetRMultiple ?? undefined, "2"));
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const submit = async (e: React.FormEvent) => {
    e.preventDefault();
    const errors: Record<string, string> = {};
    const num = (text: string, field: string, whole: boolean): number => {
      const value = parseDecimal(text);
      if (value === null || (whole && !Number.isInteger(value)))
        errors[field] = whole ? "Enter a whole number." : "Enter a number.";
      return value ?? 0;
    };
    const body = {
      name: name.trim(),
      description: description.trim() || null,
      active,
      isDefault,
      enforceCash,
      maxOpenPositions: maxOpen.trim() ? num(maxOpen, "maxOpenPositions", true) : null,
      startingCapital: num(capital, "startingCapital", false),
      stopLookback: num(stopLookback, "stopLookback", true),
      targetLookback: rule === "lookback" ? num(targetLookback, "targetLookback", true) : null,
      targetRMultiple: rule === "multiple" ? num(multiple, "targetRMultiple", false) : null,
    };
    setFieldErrors(errors);
    setFormError(null);
    if (Object.keys(errors).length > 0) return;
    setSaving(true);
    const result = await dispatch(
      saveStrategy(
        strategy ? { key: strategy.key, body } : { key: null, body: { ...body, key: key.trim().toUpperCase() } },
      ),
    );
    setSaving(false);
    if (saveStrategy.fulfilled.match(result)) {
      toast.success("Strategy saved", result.payload.name);
      onClose();
    } else if (result.payload) {
      setFieldErrors(result.payload.fieldErrors);
      setFormError(result.payload.message);
    }
  };

  return (
    <Modal
      header={strategy ? `Edit strategy ${strategy.key}` : "New strategy"}
      onClose={onClose}
      width="min(32rem, 95vw)"
    >
      <form onSubmit={(e) => void submit(e)} className="space-y-3" noValidate>
        {!strategy && (
          <TextField
            id="strategy-key"
            label="Key"
            value={key}
            onChange={(v) => setKey(v.toUpperCase())}
            maxLength={16}
            hint="A short code, such as B. It cannot be changed later."
            error={fieldErrors.key}
          />
        )}
        <TextField
          id="strategy-name"
          label="Name"
          value={name}
          onChange={setName}
          maxLength={100}
          error={fieldErrors.name}
        />
        <TextAreaField
          id="strategy-description"
          label="Description"
          value={description}
          onChange={setDescription}
          maxLength={500}
          rows={2}
          error={fieldErrors.description}
        />
        <TextField
          id="strategy-stop"
          label="Stop lookback (bars)"
          value={stopLookback}
          onChange={setStopLookback}
          inputMode="numeric"
          hint="The stop is the lowest close in this many bars."
          error={fieldErrors.stopLookback}
        />
        <SelectField id="strategy-rule" label="Target rule" value={rule} options={TARGET_RULES} onChange={setRule} />
        {rule === "lookback" ? (
          <TextField
            id="strategy-target-lookback"
            label="Target lookback (bars)"
            value={targetLookback}
            onChange={setTargetLookback}
            inputMode="numeric"
            error={fieldErrors.targetLookback}
          />
        ) : (
          <TextField
            id="strategy-target-multiple"
            label="Target (R multiple)"
            value={multiple}
            onChange={setMultiple}
            inputMode="decimal"
            error={fieldErrors.targetRMultiple}
          />
        )}
        <TextField
          id="strategy-capital"
          label="Starting capital"
          value={capital}
          onChange={setCapital}
          inputMode="decimal"
          error={fieldErrors.startingCapital}
        />
        <TextField
          id="strategy-max-open"
          label="Max open positions"
          value={maxOpen}
          onChange={setMaxOpen}
          inputMode="numeric"
          hint="Leave empty for no limit."
          error={fieldErrors.maxOpenPositions}
        />
        <Check label="Limit shares to available cash" checked={enforceCash} onChange={setEnforceCash} />
        <Check label="Active" checked={active} onChange={setActive} disabled={strategy?.isDefault} />
        <Check label="Default strategy" checked={isDefault} onChange={setIsDefault} disabled={strategy?.isDefault} />
        {fieldErrors.active && <InlineMessage severity="error">{fieldErrors.active}</InlineMessage>}
        {formError && <InlineMessage severity="error">{formError}</InlineMessage>}
        <div className="flex justify-end gap-2 pt-2">
          <Button type="button" label="Cancel" variant="outlined" onClick={onClose} />
          <Button type="submit" label="Save strategy" loading={saving} />
        </div>
      </form>
    </Modal>
  );
};
