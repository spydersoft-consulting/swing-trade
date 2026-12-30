import React, { useState } from "react";
import { Modal } from "../ui/Modal";
import { Button } from "../ui/Button";
import { FieldShell, SelectField, TextField } from "../common/Fields";
import { InlineMessage } from "../common/QueryState";
import { BROKER_LABELS } from "./labels";
import { useToast } from "../../context";
import { useAppDispatch } from "../../store/hooks";
import { importHoldings } from "../../store/slices/holdingsSlice";
import { swingTradeApi } from "../../api/swingTradeApi";
import { toProblem, type ApiProblem } from "../../api/problem";
import type {
  AccountPreviewDto,
  HoldingAccountDto,
  HoldingsImportPreviewDto,
  HoldingsImportRequest,
} from "../../api/generated/types.gen";
import { formatDate, formatMoney } from "../../utils/format";

const NEW_ACCOUNT = "new";

const toBase64 = (file: File): Promise<string> =>
  new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = () => resolve(typeof reader.result === "string" ? (reader.result.split(",", 2)[1] ?? "") : "");
    reader.onerror = () => reject(reader.error ?? new Error("Could not read the file."));
    reader.readAsDataURL(file);
  });

const messageOf = (problem: ApiProblem) => Object.values(problem.fieldErrors).join(" ") || problem.message;

const AccountSummary: React.FC<{ account: AccountPreviewDto }> = ({ account }) => {
  const changes = [
    ["Added", account.added],
    ["Removed", account.removed],
    ["Quantity changed", account.changed],
  ] as const;
  return (
    <li className="rounded-lg border border-border p-3 text-sm">
      <p className="font-medium">
        {account.name} ({BROKER_LABELS[account.broker]}
        {account.last4 && `, ending ${account.last4}`}){account.accountId === null && " - new account"}
      </p>
      <p className="text-content-muted">
        {account.positions.length} positions, {account.positions.reduce((n, p) => n + p.lots.length, 0)} lots,{" "}
        {formatMoney(account.totals.value)} as of {formatDate(account.asOf)}
      </p>
      {changes.map(
        ([label, tickers]) =>
          tickers.length > 0 && (
            <p key={label}>
              {label}: {tickers.join(", ")}
            </p>
          ),
      )}
    </li>
  );
};

export const UploadDialog: React.FC<{ accounts: HoldingAccountDto[]; onClose: () => void }> = ({
  accounts,
  onClose,
}) => {
  const dispatch = useAppDispatch();
  const toast = useToast();
  const [files, setFiles] = useState<File[]>([]);
  const [symbol, setSymbol] = useState("");
  const [chosen, setTarget] = useState("");
  const [newName, setNewName] = useState("");
  const [asOf, setAsOf] = useState("");
  const [preview, setPreview] = useState<{ request: HoldingsImportRequest; result: HoldingsImportPreviewDto } | null>(
    null,
  );
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const hasWorkbook = files.some((f) => f.name.toLowerCase().endsWith(".xlsx"));
  // Only a workbook that names no stock needs a symbol, so one says which kind of plan this is.
  const broker = symbol.trim() ? "EmployeePlan" : "ETrade";
  const stockPlans = accounts.filter((a) => a.broker === broker);
  const fallback = stockPlans.length > 0 ? String(stockPlans[0].id) : NEW_ACCOUNT;
  const target = chosen === NEW_ACCOUNT || stockPlans.some((a) => String(a.id) === chosen) ? chosen : fallback;

  // A preview describes the inputs it was made from, so changing any of them drops it.
  const change = <T,>(set: (value: T) => void) => {
    return (value: T) => {
      set(value);
      setPreview(null);
      setFormError(null);
    };
  };

  const check = async () => {
    setBusy(true);
    setFormError(null);
    try {
      const request: HoldingsImportRequest = {
        files: await Promise.all(files.map(async (f) => ({ name: f.name, content: await toBase64(f) }))),
        asOf: asOf || null,
        symbol: hasWorkbook ? symbol.trim() || null : null,
        accountId: hasWorkbook && target !== NEW_ACCOUNT ? Number(target) : null,
        newAccountName: hasWorkbook && target === NEW_ACCOUNT ? newName.trim() || null : null,
      };
      setPreview({ request, result: await swingTradeApi.previewHoldings(request) });
    } catch (error) {
      setFormError(messageOf(toProblem(error)));
    }
    setBusy(false);
  };

  const save = async (request: HoldingsImportRequest) => {
    setBusy(true);
    const result = await dispatch(importHoldings(request));
    setBusy(false);
    if (importHoldings.fulfilled.match(result)) {
      toast.success("Holdings imported");
      onClose();
    } else if (result.payload) {
      setFormError(messageOf(result.payload));
    }
  };

  return (
    <Modal header="Upload holdings" onClose={onClose} width="min(36rem, 95vw)">
      <div className="space-y-3">
        <FieldShell
          id="holdings-files"
          label="Broker files"
          hint="Fidelity positions CSV, with any tax lot CSVs, and a stock plan XLSX (E*TRADE, or Portfolio details). The files are not kept."
        >
          <input
            id="holdings-files"
            type="file"
            multiple
            accept=".csv,.xlsx"
            aria-describedby="holdings-files-hint"
            onChange={(e) => change(setFiles)(Array.from(e.target.files ?? []))}
            className="text-sm"
          />
        </FieldShell>
        {hasWorkbook && (
          <TextField
            id="holdings-symbol"
            label="Stock symbol"
            value={symbol}
            onChange={change(setSymbol)}
            maxLength={16}
            hint="Only for a Portfolio details file, which does not name its stock."
          />
        )}
        {hasWorkbook && stockPlans.length > 0 && (
          <SelectField
            id="holdings-account"
            label={`${BROKER_LABELS[broker]} account`}
            value={target}
            options={[
              ...stockPlans.map((a) => ({ value: String(a.id), label: a.name })),
              { value: NEW_ACCOUNT, label: "A new account" },
            ]}
            onChange={change(setTarget)}
          />
        )}
        {hasWorkbook && target === NEW_ACCOUNT && (
          <TextField
            id="holdings-new-name"
            label="Account name (optional)"
            value={newName}
            onChange={change(setNewName)}
            maxLength={100}
          />
        )}
        <TextField
          id="holdings-as-of"
          label="As of (optional)"
          type="date"
          value={asOf}
          onChange={change(setAsOf)}
          hint="Used for a file that has no date of its own. Today if left empty."
        />
        {preview && (
          <div className="space-y-2" data-testid="holdings-preview">
            {preview.result.warnings.map((warning) => (
              <InlineMessage key={warning} severity="warn">
                {warning}
              </InlineMessage>
            ))}
            <ul className="list-none p-0 m-0 space-y-2">
              {preview.result.accounts.map((account) => (
                <AccountSummary key={`${account.broker}-${account.last4}-${account.name}`} account={account} />
              ))}
            </ul>
          </div>
        )}
        {formError && <InlineMessage severity="error">{formError}</InlineMessage>}
        <div className="flex justify-end gap-2 pt-2">
          <Button label="Cancel" variant="outlined" onClick={onClose} />
          {preview ? (
            <Button label="Import" loading={busy} onClick={() => void save(preview.request)} />
          ) : (
            <Button label="Preview" loading={busy} disabled={files.length === 0} onClick={() => void check()} />
          )}
        </div>
      </div>
    </Modal>
  );
};
