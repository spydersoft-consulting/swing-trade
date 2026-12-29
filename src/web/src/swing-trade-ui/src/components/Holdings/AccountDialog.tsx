import React, { useState } from "react";
import { Modal } from "../ui/Modal";
import { Button } from "../ui/Button";
import { SelectField, TextField } from "../common/Fields";
import { InlineMessage } from "../common/QueryState";
import { TYPE_LABELS } from "./labels";
import { useToast } from "../../context";
import { useAppDispatch } from "../../store/hooks";
import { updateHoldingAccount } from "../../store/slices/holdingsSlice";
import type { HoldingAccountDto, HoldingAccountType } from "../../api/generated/types.gen";

const TYPE_OPTIONS = (Object.keys(TYPE_LABELS) as HoldingAccountType[]).map((value) => ({
  value,
  label: TYPE_LABELS[value],
}));

export const AccountDialog: React.FC<{ account: HoldingAccountDto; onClose: () => void }> = ({ account, onClose }) => {
  const dispatch = useAppDispatch();
  const toast = useToast();
  const [name, setName] = useState(account.name);
  const [type, setType] = useState<HoldingAccountType>(account.type);
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const [formError, setFormError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);

  const submit = async (e: React.SyntheticEvent<HTMLFormElement>) => {
    e.preventDefault();
    setSaving(true);
    setFieldErrors({});
    setFormError(null);
    const result = await dispatch(updateHoldingAccount({ id: account.id, request: { name: name.trim(), type } }));
    setSaving(false);
    if (updateHoldingAccount.fulfilled.match(result)) {
      toast.success("Account saved");
      onClose();
    } else if (result.payload) {
      setFieldErrors(result.payload.fieldErrors);
      setFormError(result.payload.message);
    }
  };

  return (
    <Modal header="Edit account" onClose={onClose} width="min(28rem, 95vw)">
      <form onSubmit={(e) => void submit(e)} className="space-y-3" noValidate>
        <TextField
          id="account-name"
          label="Name"
          value={name}
          onChange={setName}
          maxLength={100}
          error={fieldErrors.name}
        />
        <SelectField
          id="account-type"
          label="Type"
          value={type}
          options={TYPE_OPTIONS}
          onChange={setType}
          error={fieldErrors.type}
        />
        {formError && Object.keys(fieldErrors).length === 0 && (
          <InlineMessage severity="error">{formError}</InlineMessage>
        )}
        <div className="flex justify-end gap-2 pt-2">
          <Button type="button" label="Cancel" variant="outlined" onClick={onClose} />
          <Button type="submit" label="Save" loading={saving} />
        </div>
      </form>
    </Modal>
  );
};
