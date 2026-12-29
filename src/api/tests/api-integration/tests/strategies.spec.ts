import { expect, json, test } from "./fixtures";

interface Dashboard {
  openCount: number;
}

test("a second strategy holds the same ticker with its own levels and results", async ({ api, tracked }) => {
  const key = `E${Date.now().toString(36).toUpperCase()}`;
  const strategy = {
    name: "End-to-end", active: true, isDefault: false, maxOpenPositions: null, enforceCash: false,
    startingCapital: 2000, stopLookback: 10, targetLookback: null, targetRMultiple: 2,
  };
  await json(await api.admin.post("/api/v1/strategies", { data: { ...strategy, key } }), 201);
  try {
    const open = { ticker: "XLV", status: "Open", openDate: "2026-10-09", shares: 2, entryPrice: 50 } as const;
    const first = await tracked.trade({ ...open, stopPrice: 48, targetPrice: 55 });
    const second = await tracked.trade({ ...open, stopPrice: 47, targetPrice: 56, strategy: key });

    const again = await api.trader.post("/api/v1/trades", { data: { ...open, stopPrice: 47, targetPrice: 56, strategy: key } });
    expect(again.status()).toBe(400);

    const dashboard = async (query = "") => json<Dashboard>(await api.reader.get(`/api/v1/dashboard${query}`));
    const before = await dashboard();
    await json(await api.trader.post(`/api/v1/trades/${second.id}/close`, { data: { exitPrice: 56, exitDate: "2026-10-12" } }));

    expect(await dashboard()).toEqual(before);
    expect((await dashboard(`?strategy=${key}`)).openCount).toBe(0);
    expect(await json(await api.reader.get(`/api/v1/trades/${first.id}`))).toMatchObject({ status: "Open", stopPrice: 48 });
  } finally {
    await json(await api.admin.put(`/api/v1/strategies/${key}`, { data: { ...strategy, active: false } }));
  }
});

test("strategies are read by anyone with a role and written by an admin only", async ({ api }) => {
  await json(await api.reader.get("/api/v1/strategies"));
  expect((await api.trader.post("/api/v1/strategies", { data: {} })).status()).toBe(403);
});
