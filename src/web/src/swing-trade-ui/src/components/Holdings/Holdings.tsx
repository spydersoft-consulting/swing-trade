import React, { useEffect, useState } from "react";
import { FontAwesomeIcon } from "@fortawesome/react-fontawesome";
import { faCoins, faFileArrowUp, faScaleBalanced, faWallet } from "@fortawesome/free-solid-svg-icons";
import { Button } from "../ui/Button";
import { ConfirmDialog } from "../ui/ConfirmDialog";
import { PageHeader } from "../layout/PageHeader";
import { KpiTile } from "../layout/KpiTile";
import { EmptyBlock, ErrorBlock, InlineMessage, LoadingBlock } from "../common/QueryState";
import { AccountCard } from "./AccountCard";
import { UploadDialog } from "./UploadDialog";
import { gainTone } from "./labels";
import { useAuth } from "../../context";
import { useAppDispatch, useAppSelector } from "../../store/hooks";
import { fetchHoldings } from "../../store/slices/holdingsSlice";
import { formatMoney } from "../../utils/format";

export const Holdings: React.FC = () => {
  const dispatch = useAppDispatch();
  const { canWrite } = useAuth();
  const { data, status, error } = useAppSelector((s) => s.holdings);
  const [uploading, setUploading] = useState(false);

  useEffect(() => {
    if (canWrite) void dispatch(fetchHoldings());
  }, [canWrite, dispatch]);

  if (!canWrite) {
    return (
      <div className="space-y-4">
        <PageHeader title="Holdings" />
        <InlineMessage severity="info">Holdings are shown only to the trader and admin roles.</InlineMessage>
      </div>
    );
  }

  const totals = data?.totals;
  return (
    <div className="space-y-4">
      <PageHeader
        title="Holdings"
        subtitle="Vested positions from your broker downloads. Kept apart from trades, sizing and account value."
        actions={
          <Button
            label="Upload files"
            icon={<FontAwesomeIcon icon={faFileArrowUp} />}
            size="sm"
            onClick={() => setUploading(true)}
          />
        }
      />

      {status === "loading" && !data && <LoadingBlock label="Loading holdings" />}
      {status === "failed" && (
        <ErrorBlock problem={error} onRetry={() => void dispatch(fetchHoldings())} title="Could not load holdings" />
      )}
      {data && data.accounts.length === 0 && (
        <EmptyBlock>No holdings yet. Upload a Fidelity or E*TRADE download to see them here.</EmptyBlock>
      )}
      {totals && data.accounts.length > 0 && (
        <>
          <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
            <KpiTile icon={faWallet} label="Value" value={formatMoney(totals.value)} testId="holdings-value" />
            <KpiTile icon={faCoins} label="Cost basis" value={formatMoney(totals.costBasis)} />
            <KpiTile
              icon={faScaleBalanced}
              label="Unrealized gain"
              value={formatMoney(totals.gain)}
              tone={gainTone(totals.gain)}
              detail={
                totals.positionsWithoutCostBasis > 0
                  ? `${totals.positionsWithoutCostBasis} without a cost basis, not counted`
                  : undefined
              }
            />
          </div>
          <p className="text-meta text-content-muted">
            Securities use the latest stored daily close, or the file&apos;s value where there is none. Holding periods
            are informational, not tax advice.
          </p>
          {data.accounts.map((account) => (
            <AccountCard key={account.id} account={account} />
          ))}
        </>
      )}

      {uploading && <UploadDialog accounts={data?.accounts ?? []} onClose={() => setUploading(false)} />}
      <ConfirmDialog />
    </div>
  );
};
