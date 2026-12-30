// @vitest-environment jsdom
import { cleanup, fireEvent, render, screen } from "@testing-library/react";
import { afterEach, describe, expect, it } from "vitest";
import Holdings from "./Holdings";
import TradeChart from "./TradeChart";
import Trades from "./Trades";
import Watchlist from "./Watchlist";
import { data, openTrade } from "./testData";

afterEach(cleanup);

const text = () => document.body.textContent ?? "";

describe("Trades", () => {
  it("lists open and planned trades without amounts", () => {
    render(<Trades data={data} interactive={false} settings={{}} />);

    expect(screen.getByText("AAA")).toBeTruthy();
    expect(screen.getByText("BBB")).toBeTruthy();
    expect(text()).toContain("+1.00R");
    expect(text()).toContain("(stale)");
    expect(text()).not.toContain("P&L");
    expect(screen.queryAllByRole("button")).toHaveLength(0);
  });

  it("shows amounts when the data holds them", () => {
    const trade = { ...openTrade, shares: 10, position: 1040, risk: 60, gain: 60 };
    render(<Trades data={{ ...data, trades: [trade] }} interactive={false} settings={{}} />);

    expect(text()).toContain("10 sh");
    expect(text()).toContain("P&L");
  });

  it("filters by status and says when nothing matches", () => {
    const view = render(<Trades data={data} interactive={false} settings={{ show: "planned" }} />);
    expect(screen.queryByText("AAA")).toBeNull();

    view.rerender(<Trades data={{ ...data, trades: [] }} interactive={false} settings={{ show: "open" }} />);
    expect(screen.getByText("No open trades")).toBeTruthy();
  });

  it("opens a chart on tap and goes back", () => {
    render(<Trades data={data} interactive settings={{}} />);

    fireEvent.click(screen.getByText("AAA"));
    expect(screen.getByRole("img", { name: /AAA closes/ })).toBeTruthy();
    expect(document.querySelectorAll("[data-level]")).toHaveLength(3);

    fireEvent.click(screen.getByRole("button", { name: "Back to all trades" }));
    expect(screen.queryByRole("img")).toBeNull();
  });

  it("draws nothing before the first fetch", () => {
    render(<Trades data={undefined} interactive={false} settings={{}} />);
    expect(text()).toBe("");
  });
});

describe("TradeChart", () => {
  it("shows the first open trade by default and the chosen ticker otherwise", () => {
    const view = render(<TradeChart data={data} settings={{}} />);
    expect(screen.getByRole("img", { name: /AAA closes/ })).toBeTruthy();

    view.rerender(<TradeChart data={data} settings={{ ticker: " bbb " }} />);
    expect(screen.getByRole("img", { name: /BBB closes/ })).toBeTruthy();
  });

  it("says when there is no trade for the ticker, or no history", () => {
    const view = render(<TradeChart data={data} settings={{ ticker: "ZZZ" }} />);
    expect(screen.getByText("No planned or open trade for ZZZ")).toBeTruthy();

    view.rerender(<TradeChart data={{ ...data, series: {} }} settings={{}} />);
    expect(screen.getByText("No history")).toBeTruthy();
  });
});

describe("Holdings", () => {
  it("lists weights and the day's change without amounts", () => {
    render(<Holdings data={data} />);

    expect(screen.getByText("AAA")).toBeTruthy();
    expect(screen.getByText("62.5%")).toBeTruthy();
    expect(screen.getByText("+1.0%")).toBeTruthy();
    expect(screen.getByText("Cash")).toBeTruthy();
    expect(screen.getByText(/^file /)).toBeTruthy();
    expect(screen.getByText("$101.25")).toBeTruthy();
    expect(screen.getAllByText(/\$/)).toHaveLength(2);
  });

  it("shows amounts when the data holds them", () => {
    const [first] = data.holdings!.rows;
    const holdings = { ...data.holdings!, value: 1600, gain: -50, rows: [{ ...first, value: 1000, gain: 200 }] };
    render(<Holdings data={{ ...data, holdings }} />);

    expect(screen.getByText("$1,600.00")).toBeTruthy();
    expect(screen.getByText("-$50.00")).toBeTruthy();
    expect(screen.getByText("+$200.00")).toBeTruthy();
  });

  it("says why there are no rows, and draws nothing before the first fetch", () => {
    const problem = "This account cannot read holdings";
    const view = render(<Holdings data={{ ...data, holdings: { rows: [], value: null, gain: null, problem } }} />);
    expect(screen.getByText(problem)).toBeTruthy();

    view.rerender(<Holdings data={undefined} />);
    expect(view.container.textContent).toBe("");
  });
});

describe("Watchlist", () => {
  it("lists each ticker with its signal, price and distance from the average", () => {
    render(<Watchlist data={data} />);

    expect(screen.getByText("Pullback candidate · Uptrend")).toBeTruthy();
    expect(screen.getByText("$41.20")).toBeTruthy();
    expect(text()).toContain("+0.6% vs MA20");
    expect(text()).toContain("-2.4% vs MA20");
    expect(screen.getByText("–")).toBeTruthy();
    expect(screen.getAllByText(/\(stale\)/)).toHaveLength(1);
  });

  it("says when nothing is watched, and draws nothing before the first fetch", () => {
    const view = render(<Watchlist data={{ ...data, watchlist: [] }} />);
    expect(screen.getByText("Nothing on the watchlist")).toBeTruthy();

    view.rerender(<Watchlist data={undefined} />);
    expect(view.container.textContent).toBe("");
  });
});
