// All account numbers, symbols and amounts are made up. The spec removes the upload it makes.
import { expect, test } from "@playwright/test";
import { login, openScreen, watchConsole } from "./support";

const file = (name: string, lines: string[]) => ({ name, mimeType: "text/csv", buffer: Buffer.from(lines.join("\r\n")) });

const positions = file("positions.csv", [
  "Account number,Account name,Symbol,Description,Quantity,Last price,Current value,Cost basis total,Average cost basis,Type",
  "Z00004321,Web E2E,AAA,ALPHA CORP,5,$20.00,$100.00,$50.00,$10.00,Cash",
  "",
  '"Date downloaded Oct-09-2026 10:00 a.m ET"',
]);

const lots = file("AAA_lots.csv", [
  "AAA (ALPHA CORP)",
  "Z00004321 (Web E2E)",
  "",
  '"Acquired","Term","Current value","Quantity","Average cost basis","Cost basis total","Share source","Grant date"',
  '"01/15/2025","Long","$100.00","5","$10.00","$50.00","Restricted stock","01/15/2024"',
]);

test("a trader uploads holdings, sees the lots and undoes the upload", async ({ page }) => {
  const consoleErrors = watchConsole(page);
  await login(page, "trader");
  await openScreen(page, "Holdings");

  await page.getByRole("button", { name: "Upload files" }).click();
  const dialog = page.getByRole("dialog", { name: "Upload holdings" });
  await dialog.getByLabel("Broker files").setInputFiles([positions, lots]);
  await dialog.getByRole("button", { name: "Preview" }).click();
  await expect(dialog.getByTestId("holdings-preview")).toContainText("1 positions, 1 lots, $100.00");
  await dialog.getByRole("button", { name: "Import" }).click();
  await expect(dialog).toBeHidden();

  const account = page.getByRole("region", { name: "Web E2E" });
  await account.getByRole("button", { name: "AAA lots" }).click();
  await expect(account.getByRole("table", { name: "AAA tax lots" })).toContainText("Jan 15, 2025");

  await page.getByRole("button", { name: "Undo latest upload for Web E2E" }).click();
  await page.getByRole("button", { name: "Remove" }).click();
  await expect(account).toBeHidden();
  expect(consoleErrors()).toEqual([]);
});

test("a reader is not offered holdings", async ({ page }) => {
  await login(page, "reader");
  await expect(page.getByRole("navigation", { name: "Screens" }).getByRole("link", { name: "Trades" })).toBeVisible();
  await expect(page.getByRole("navigation", { name: "Screens" }).getByRole("link", { name: "Holdings" })).toHaveCount(0);
});
