import { createSlice } from "@reduxjs/toolkit";
import { swingTradeApi } from "../../api/swingTradeApi";
import { toProblem, type ApiProblem } from "../../api/problem";
import type { HoldingsDto, HoldingsImportRequest, UpdateHoldingAccountRequest } from "../../api/generated/types.gen";
import { createAppThunk, type LoadStatus } from "../thunk";

interface HoldingsState {
  data: HoldingsDto | null;
  status: LoadStatus;
  error: ApiProblem | null;
}

const initialState: HoldingsState = { data: null, status: "idle", error: null };

export const fetchHoldings = createAppThunk("holdings/fetch", async (_: void, { rejectWithValue }) => {
  try {
    return await swingTradeApi.holdings();
  } catch (error) {
    return rejectWithValue(toProblem(error));
  }
});

export const importHoldings = createAppThunk(
  "holdings/import",
  async (request: HoldingsImportRequest, { rejectWithValue }) => {
    try {
      return await swingTradeApi.importHoldings(request);
    } catch (error) {
      return rejectWithValue(toProblem(error));
    }
  },
);

export const deleteHoldingsImport = createAppThunk("holdings/delete", async (id: number, { rejectWithValue }) => {
  try {
    return await swingTradeApi.deleteHoldingsImport(id);
  } catch (error) {
    return rejectWithValue(toProblem(error));
  }
});

export const updateHoldingAccount = createAppThunk(
  "holdings/updateAccount",
  async ({ id, request }: { id: number; request: UpdateHoldingAccountRequest }, { rejectWithValue }) => {
    try {
      return await swingTradeApi.updateHoldingAccount(id, request);
    } catch (error) {
      return rejectWithValue(toProblem(error));
    }
  },
);

const holdingsSlice = createSlice({
  name: "holdings",
  initialState,
  reducers: {},
  extraReducers: (builder) => {
    builder
      .addCase(fetchHoldings.pending, (state) => {
        state.status = "loading";
        state.error = null;
      })
      .addCase(fetchHoldings.rejected, (state, action) => {
        state.status = "failed";
        state.error = action.payload ?? toProblem(action.error);
      });
    // Every change answers with the whole of the holdings.
    for (const thunk of [fetchHoldings, importHoldings, deleteHoldingsImport, updateHoldingAccount]) {
      builder.addCase(thunk.fulfilled, (state, action) => {
        state.status = "succeeded";
        state.data = action.payload;
      });
    }
  },
});

export const holdingsSliceReducer = holdingsSlice.reducer;
