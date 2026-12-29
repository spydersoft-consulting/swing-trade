import React, { useState } from "react";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faChevronDown, faChevronRight, faPen, faRotateLeft } from "@fortawesome/free-solid-svg-icons";
import { Button } from "../ui/Button";
import { confirmDialog } from "../ui/confirmDialogStore";
import { Pill } from "../common/Badges";
import { AccountDialog } from "./AccountDialog";
import { BROKER_LABELS, TYPE_LABELS } from "./labels";
import { PositionsTable } from "./PositionsTable";
import { useToast } from "../../context";
import { useAppDispatch } from "../../store/hooks";
import { deleteHoldingsImport } from "../../store/slices/holdingsSlice";
import type { HoldingAccountDto } from "../../api/generated/types.gen";
import { todayInNewYork } from "../../utils/dates";
import { formatDate, formatMoney, pnlClass } from "../../utils/format";

const STALE_DAYS = 45;
const ageInDays = (iso: string) => (Date.parse(todayInNewYork()) - Date.parse(iso)) / 86_400_000;

export const AccountCard: React.FC<{ account: HoldingAccountDto }> = ({ account }) => {
  const dispatch = useAppDispatch();
  const toast = useToast();
  const [open, setOpen] = useState(true);
  const [editing, setEditing] = useState(false);

  const undo = () =>
    confirmDialog({
      header: "Undo the latest upload",
      message: `Remove the upload dated ${formatDate(account.asOf)} from ${account.name}? The upload before it comes back; with none left, the account is removed.`,
      acceptLabel: "Remove",
      rejectLabel: "Cancel",
      accept: async () => {
        const result = await dispatch(deleteHoldingsImport(account.importId));
        if (deleteHoldingsImport.fulfilled.match(result)) toast.success("Upload removed");
        else toast.error(result.payload?.message ?? "Could not remove the upload");
      },
    });

  return (
    <section className="rounded-xl bg-surface border border-border p-4" aria-label={account.name}>
      <div className="flex flex-wrap items-center gap-2">
        <button
          type="button"
          aria-expanded={open}
          onClick={() => setOpen(!open)}
          className="flex items-center gap-2 bg-transparent border-0 p-0 cursor-pointer text-base font-semibold text-content"
        >
          <FontAwesomeIcon icon={open ? faChevronDown : faChevronRight} aria-hidden="true" />
          {account.name}
        </button>
        <span className="text-meta text-content-muted">
          {BROKER_LABELS[account.broker]} &middot; {TYPE_LABELS[account.type]}
          {account.last4 && <> &middot; ending {account.last4}</>} &middot; quantities as of {formatDate(account.asOf)}
        </span>
        {ageInDays(account.asOf) > STALE_DAYS && <Pill tone="warn">Out of date</Pill>}
        <div className="flex items-center gap-1 ml-auto">
          <span className="font-numeric text-sm">
            {formatMoney(account.totals.value)}{" "}
            <span className={pnlClass(account.totals.gain)}>({formatMoney(account.totals.gain)})</span>
          </span>
          <Button
            variant="text"
            size="sm"
            aria-label={`Edit ${account.name}`}
            icon={<FontAwesomeIcon icon={faPen} />}
            onClick={() => setEditing(true)}
          />
          <Button
            variant="text"
            size="sm"
            aria-label={`Undo latest upload for ${account.name}`}
            icon={<FontAwesomeIcon icon={faRotateLeft} />}
            onClick={undo}
          />
        </div>
      </div>
      {open && <PositionsTable account={account.name} positions={account.positions} />}
      {editing && <AccountDialog account={account} onClose={() => setEditing(false)} />}
    </section>
  );
};
