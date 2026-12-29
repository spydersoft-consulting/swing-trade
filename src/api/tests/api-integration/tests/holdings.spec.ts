// All account numbers, symbols and amounts are made up. The spec deletes the import it creates.
import { expect, expectFieldErrors, json, test } from "./fixtures";

interface Holdings {
  accounts: { importId: number; last4: string | null; positions: { ticker: string; lots: unknown[] }[] }[];
}

const file = (name: string, lines: string[]) => ({ name, content: Buffer.from(lines.join("\r\n")).toString("base64") });

const positions = file("positions.csv", [
  "Account number,Account name,Symbol,Description,Quantity,Last price,Current value,Cost basis total,Average cost basis,Type",
  "Z00009876,E2E,AAA,ALPHA CORP,5,$20.00,$100.00,$50.00,$10.00,Cash",
  "",
  '"Date downloaded Oct-09-2026 10:00 a.m ET"',
]);

const lots = file("AAA_lots.csv", [
  "AAA (ALPHA CORP)",
  "Z00009876 (E2E)",
  "",
  '"Acquired","Term","Current value","Quantity","Average cost basis","Cost basis total","Share source","Grant date"',
  '"01/15/2025","Long","$100.00","5","$10.00","$50.00","Restricted stock","01/15/2024"',
]);

test("a trader previews, imports, reads and deletes holdings", async ({ api }) => {
  const data = { files: [positions, lots] };

  expect((await api.trader.post("/api/v1/holdings/imports/preview", { data })).status()).toBe(200);
  const imported = await json<Holdings>(await api.trader.post("/api/v1/holdings/imports", { data }));
  const account = imported.accounts.find((a) => a.last4 === "9876")!;
  const listed = await json<Holdings>(await api.trader.get("/api/v1/holdings"));

  expect(account.positions[0].lots).toHaveLength(1);
  expect(listed.accounts.some((a) => a.importId === account.importId)).toBe(true);
  expect((await api.trader.delete(`/api/v1/holdings/imports/${account.importId}`)).status()).toBe(200);
});

test("an unknown file is rejected with a field error", async ({ api }) => {
  await expectFieldErrors(await api.trader.post("/api/v1/holdings/imports", { data: { files: [file("x.csv", ["a,b"])] } }), "Files");
});

test("a reader may not see or upload holdings", async ({ api }) => {
  expect((await api.reader.get("/api/v1/holdings")).status()).toBe(403);
  expect((await api.reader.post("/api/v1/holdings/imports", { data: { files: [positions] } })).status()).toBe(403);
});
