import { screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { AxiosError, AxiosHeaders } from "axios";
import { beforeEach, describe, expect, it, vi } from "vitest";
import { Holdings } from "./Holdings";
import { swingTradeApi } from "../../api/swingTradeApi";
import { renderScreen, type Persona } from "../../test/utils";
import type { HoldingsDto, HoldingsImportPreviewDto } from "../../api/generated/types.gen";

vi.mock("../../api/swingTradeApi", () => ({
  swingTradeApi: {
    holdings: vi.fn(),
    previewHoldings: vi.fn(),
    importHoldings: vi.fn(),
    deleteHoldingsImport: vi.fn(),
    updateHoldingAccount: vi.fn(),
  },
}));

const api = vi.mocked(swingTradeApi);

// Made-up data.
const holdings: HoldingsDto = {
  totals: { value: 800, costBasis: 150, gain: 150, positionsWithoutCostBasis: 0 },
  accounts: [
    {
      id: 1,
      broker: "ETrade",
      name: "Stock plan",
      last4: null,
      type: "StockPlan",
      importId: 7,
      asOf: "2020-01-02",
      totals: { value: 800, costBasis: 150, gain: 150, positionsWithoutCostBasis: 0 },
      positions: [
        {
          ticker: "AAA",
          description: "ALPHA CORP",
          kind: "Security",
          quantity: 15,
          price: 20,
          value: 300,
          costBasis: 150,
          gain: 150,
          priceDate: "2026-10-12",
          atClose: true,
          dayChangePercent: null,
          lots: [
            {
              acquired: "2025-01-15",
              quantity: 15,
              costBasis: 150,
              origin: "Vest",
              grantDate: null,
              term: "Long",
              value: 300,
              gain: 150,
            },
          ],
        },
        {
          ticker: "CASH",
          description: "MONEY MARKET",
          kind: "Cash",
          quantity: null,
          price: null,
          value: 500,
          costBasis: null,
          gain: null,
          priceDate: "2020-01-02",
          atClose: false,
          dayChangePercent: null,
          lots: [],
        },
      ],
    },
  ],
};

const preview: HoldingsImportPreviewDto = {
  warnings: ["x.csv: not imported."],
  accounts: [
    {
      accountId: 1,
      broker: "ETrade",
      name: "Stock plan",
      last4: null,
      asOf: "2026-10-09",
      totals: holdings.totals,
      positions: holdings.accounts[0].positions,
      added: ["BBB"],
      removed: [],
      changed: [],
    },
  ],
};

const renderHoldings = (persona: Persona = "trader") => renderScreen(<Holdings />, { persona });
const account = () => screen.findByRole("region", { name: "Stock plan" });

beforeEach(() => {
  vi.resetAllMocks();
  api.holdings.mockResolvedValue(holdings);
});

describe("Holdings", () => {
  it("shows totals and positions, and expands a position into its lots", async () => {
    const user = userEvent.setup();
    renderHoldings();

    const region = await account();
    expect(screen.getByTestId("holdings-value")).toHaveTextContent("$800.00");
    expect(region).toHaveTextContent("Out of date");
    expect(region).toHaveTextContent("close Oct 12, 2026");
    expect(screen.queryByRole("table", { name: "AAA tax lots" })).not.toBeInTheDocument();

    await user.click(within(region).getByRole("button", { name: "AAA lots" }));
    const lots = screen.getByRole("table", { name: "AAA tax lots" });
    expect(lots).toHaveTextContent("Vest");
    expect(lots).toHaveTextContent("Long term");
    expect(within(region).queryByRole("button", { name: "CASH lots" })).not.toBeInTheDocument();
  });

  it("does not ask for holdings on behalf of a reader", () => {
    renderHoldings("reader");
    expect(screen.getByRole("status")).toHaveTextContent("trader and admin");
    expect(api.holdings).not.toHaveBeenCalled();
  });

  it("says so when there is nothing to show", async () => {
    api.holdings.mockResolvedValue({ totals: holdings.totals, accounts: [] });
    renderHoldings();
    expect(await screen.findByText(/No holdings yet/)).toBeInTheDocument();
  });

  it("previews an upload, then imports what was previewed", async () => {
    const user = userEvent.setup();
    api.previewHoldings.mockResolvedValue(preview);
    api.importHoldings.mockResolvedValue(holdings);
    renderHoldings();
    await account();

    await user.click(screen.getByRole("button", { name: "Upload files" }));
    const dialog = screen.getByRole("dialog", { name: "Upload holdings" });
    expect(within(dialog).getByRole("button", { name: "Preview" })).toBeDisabled();
    await user.upload(within(dialog).getByLabelText("Broker files"), new File(["abc"], "plan.xlsx"));
    await user.click(within(dialog).getByRole("button", { name: "Preview" }));

    const summary = await within(dialog).findByTestId("holdings-preview");
    expect(summary).toHaveTextContent("Added: BBB");
    expect(summary).toHaveTextContent("x.csv: not imported.");
    expect(api.importHoldings).not.toHaveBeenCalled();

    await user.click(within(dialog).getByRole("button", { name: "Import" }));
    await waitFor(() => expect(screen.queryByRole("dialog")).not.toBeInTheDocument());
    const files = [{ name: "plan.xlsx", content: "YWJj" }];
    const request = { files, asOf: null, symbol: null, accountId: 1, newAccountName: null };
    expect(api.previewHoldings).toHaveBeenCalledWith(request);
    expect(api.importHoldings).toHaveBeenCalledWith(request);
  });

  it("drops the preview when an input changes, and shows why a file was rejected", async () => {
    const user = userEvent.setup();
    api.previewHoldings.mockResolvedValueOnce(preview).mockRejectedValueOnce(
      new AxiosError("bad", "400", undefined, undefined, {
        status: 400,
        statusText: "",
        headers: {},
        config: { headers: new AxiosHeaders() },
        data: { errors: { Files: ["plan.xlsx: The file could not be read."] } },
      }),
    );
    renderHoldings();
    await account();

    await user.click(screen.getByRole("button", { name: "Upload files" }));
    const dialog = screen.getByRole("dialog", { name: "Upload holdings" });
    await user.upload(within(dialog).getByLabelText("Broker files"), new File(["abc"], "plan.xlsx"));
    await user.click(within(dialog).getByRole("button", { name: "Preview" }));
    await within(dialog).findByTestId("holdings-preview");

    await user.selectOptions(within(dialog).getByLabelText("E*TRADE account"), "new");
    expect(within(dialog).queryByTestId("holdings-preview")).not.toBeInTheDocument();
    await user.click(within(dialog).getByRole("button", { name: "Preview" }));

    expect(await within(dialog).findByRole("alert")).toHaveTextContent("The file could not be read.");
  });

  it("sends the symbol for a file that names none, against that plan's accounts", async () => {
    const user = userEvent.setup();
    api.previewHoldings.mockResolvedValue(preview);
    renderHoldings();
    await account();

    await user.click(screen.getByRole("button", { name: "Upload files" }));
    const dialog = screen.getByRole("dialog", { name: "Upload holdings" });
    await user.upload(within(dialog).getByLabelText("Broker files"), new File(["abc"], "plan.xlsx"));
    await user.type(within(dialog).getByLabelText("Stock symbol"), "ccc");
    expect(within(dialog).queryByLabelText("E*TRADE account")).not.toBeInTheDocument();
    await user.click(within(dialog).getByRole("button", { name: "Preview" }));

    expect(api.previewHoldings).toHaveBeenCalledWith(expect.objectContaining({ symbol: "ccc", accountId: null }));
  });

  it("renames an account", async () => {
    const user = userEvent.setup();
    api.updateHoldingAccount.mockResolvedValue(holdings);
    renderHoldings();
    await account();

    await user.click(screen.getByRole("button", { name: "Edit Stock plan" }));
    const dialog = screen.getByRole("dialog", { name: "Edit account" });
    await user.clear(within(dialog).getByLabelText("Name"));
    await user.type(within(dialog).getByLabelText("Name"), "Plan");
    await user.click(within(dialog).getByRole("button", { name: "Save" }));

    expect(api.updateHoldingAccount).toHaveBeenCalledWith(1, { name: "Plan", type: "StockPlan" });
  });

  it("removes the latest upload after confirming", async () => {
    const user = userEvent.setup();
    api.deleteHoldingsImport.mockResolvedValue({ totals: holdings.totals, accounts: [] });
    renderHoldings();
    await account();

    await user.click(screen.getByRole("button", { name: "Undo latest upload for Stock plan" }));
    await user.click(screen.getByRole("button", { name: "Remove" }));

    expect(api.deleteHoldingsImport).toHaveBeenCalledWith(7);
    expect(await screen.findByText(/No holdings yet/)).toBeInTheDocument();
  });
});
