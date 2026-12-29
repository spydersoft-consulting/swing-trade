import {
  deleteApiV1HoldingsImportsById,
  deleteApiV1TradesById,
  getApiV1Holdings,
  postApiV1HoldingsImports,
  postApiV1HoldingsImportsPreview,
  putApiV1HoldingsAccountsById,
  getApiV1AuthInfo,
  getApiV1Dashboard,
  getApiV1DashboardComparison,
  getApiV1Strategies,
  postApiV1Strategies,
  putApiV1StrategiesByKey,
  getApiV1Instruments,
  getApiV1InstrumentsByTickerBars,
  getApiV1McpCalls,
  getApiV1McpInfo,
  getApiV1Notes,
  getApiV1RefreshRuns,
  getApiV1RefreshRunsById,
  getApiV1Settings,
  getApiV1Trades,
  getApiV1Watchlist,
  postApiV1Instruments,
  postApiV1Notes,
  postApiV1Refresh,
  postApiV1Sizer,
  postApiV1Trades,
  postApiV1TradesByIdCancel,
  postApiV1TradesByIdClose,
  postApiV1TradesByIdFill,
  putApiV1InstrumentsByTicker,
  putApiV1Settings,
  putApiV1TradesById,
} from "./generated/sdk.gen";
import type {
  AuthInfoDto,
  BarsDto,
  CloseTradeRequest,
  CreateInstrumentRequest,
  CreateNoteRequest,
  CreateStrategyRequest,
  CreateTradeRequest,
  DashboardDto,
  FillTradeRequest,
  HoldingsDto,
  HoldingsImportPreviewDto,
  HoldingsImportRequest,
  InstrumentDto,
  McpCallDto,
  McpInfoDto,
  NoteDto,
  NoteKind,
  PagedResultOfRefreshRunDto,
  RefreshRunDto,
  SettingsDto,
  SizerRequest,
  SizerResultDto,
  StrategyComparisonDto,
  StrategyDto,
  TradeDto,
  UpdateHoldingAccountRequest,
  UpdateInstrumentRequest,
  UpdateSettingsRequest,
  UpdateStrategyRequest,
  UpdateTradeRequest,
  WatchlistRowDto,
} from "./generated/types.gen";
import "./client";

// Thin wrappers over the generated client. Each one throws the AxiosError on failure (throwOnError), which the
// slices turn into an ApiProblem. They return exactly what the API returned.
const t = { throwOnError: true } as const;

export const swingTradeApi = {
  authInfo: async (): Promise<AuthInfoDto> => (await getApiV1AuthInfo({ ...t })).data,

  watchlist: async (): Promise<WatchlistRowDto[]> => (await getApiV1Watchlist({ ...t })).data,
  bars: async (ticker: string, days = 120): Promise<BarsDto> =>
    (await getApiV1InstrumentsByTickerBars({ ...t, path: { ticker }, query: { Days: days } })).data,
  instruments: async (): Promise<InstrumentDto[]> => (await getApiV1Instruments({ ...t })).data,
  createInstrument: async (body: CreateInstrumentRequest): Promise<InstrumentDto> =>
    (await postApiV1Instruments({ ...t, body })).data,
  updateInstrument: async (ticker: string, body: UpdateInstrumentRequest): Promise<InstrumentDto> =>
    (await putApiV1InstrumentsByTicker({ ...t, path: { ticker }, body })).data,

  trades: async (): Promise<TradeDto[]> => (await getApiV1Trades({ ...t })).data,
  createTrade: async (body: CreateTradeRequest): Promise<TradeDto> => (await postApiV1Trades({ ...t, body })).data,
  updateTrade: async (id: number, body: UpdateTradeRequest): Promise<TradeDto> =>
    (await putApiV1TradesById({ ...t, path: { id }, body })).data,
  deleteTrade: async (id: number): Promise<void> => {
    await deleteApiV1TradesById({ ...t, path: { id } });
  },
  fillTrade: async (id: number, body: FillTradeRequest): Promise<TradeDto> =>
    (await postApiV1TradesByIdFill({ ...t, path: { id }, body })).data,
  closeTrade: async (id: number, body: CloseTradeRequest): Promise<TradeDto> =>
    (await postApiV1TradesByIdClose({ ...t, path: { id }, body })).data,
  cancelTrade: async (id: number): Promise<TradeDto> => (await postApiV1TradesByIdCancel({ ...t, path: { id } })).data,

  size: async (body: SizerRequest): Promise<SizerResultDto> => (await postApiV1Sizer({ ...t, body })).data,

  dashboard: async (strategy?: string): Promise<DashboardDto> =>
    (await getApiV1Dashboard({ ...t, query: strategy ? { strategy } : undefined })).data,
  strategyComparison: async (): Promise<StrategyComparisonDto[]> => (await getApiV1DashboardComparison({ ...t })).data,

  strategies: async (): Promise<StrategyDto[]> => (await getApiV1Strategies({ ...t })).data,
  createStrategy: async (body: CreateStrategyRequest): Promise<StrategyDto> =>
    (await postApiV1Strategies({ ...t, body })).data,
  updateStrategy: async (key: string, body: UpdateStrategyRequest): Promise<StrategyDto> =>
    (await putApiV1StrategiesByKey({ ...t, path: { key }, body })).data,

  notes: async (kind?: NoteKind): Promise<NoteDto[]> =>
    (await getApiV1Notes({ ...t, query: kind ? { Kind: kind } : undefined })).data,
  createNote: async (body: CreateNoteRequest): Promise<NoteDto> => (await postApiV1Notes({ ...t, body })).data,

  holdings: async (): Promise<HoldingsDto> => (await getApiV1Holdings({ ...t })).data,
  previewHoldings: async (body: HoldingsImportRequest): Promise<HoldingsImportPreviewDto> =>
    (await postApiV1HoldingsImportsPreview({ ...t, body })).data,
  importHoldings: async (body: HoldingsImportRequest): Promise<HoldingsDto> =>
    (await postApiV1HoldingsImports({ ...t, body })).data,
  deleteHoldingsImport: async (id: number): Promise<HoldingsDto> =>
    (await deleteApiV1HoldingsImportsById({ ...t, path: { id } })).data,
  updateHoldingAccount: async (id: number, body: UpdateHoldingAccountRequest): Promise<HoldingsDto> =>
    (await putApiV1HoldingsAccountsById({ ...t, path: { id }, body })).data,

  settings: async (): Promise<SettingsDto> => (await getApiV1Settings({ ...t })).data,
  updateSettings: async (body: UpdateSettingsRequest): Promise<SettingsDto> =>
    (await putApiV1Settings({ ...t, body })).data,

  startRefresh: async (): Promise<RefreshRunDto> => (await postApiV1Refresh({ ...t })).data,
  refreshRun: async (id: number): Promise<RefreshRunDto> =>
    (await getApiV1RefreshRunsById({ ...t, path: { id } })).data,
  refreshRuns: async (pageSize = 1): Promise<PagedResultOfRefreshRunDto> =>
    (await getApiV1RefreshRuns({ ...t, query: { Page: 1, PageSize: pageSize } })).data,

  mcpInfo: async (): Promise<McpInfoDto> => (await getApiV1McpInfo({ ...t })).data,
  mcpCalls: async (take = 20): Promise<McpCallDto[]> => (await getApiV1McpCalls({ ...t, query: { take } })).data,
};
