import { createSlice } from "@reduxjs/toolkit";
import { swingTradeApi } from "../../api/swingTradeApi";
import { toProblem, type ApiProblem } from "../../api/problem";
import type { CreateStrategyRequest, StrategyDto, UpdateStrategyRequest } from "../../api/generated/types.gen";
import { createAppThunk, type LoadStatus } from "../thunk";

interface StrategiesState {
  items: StrategyDto[];
  status: LoadStatus;
  error: ApiProblem | null;
}

const initialState: StrategiesState = { items: [], status: "idle", error: null };

export const fetchStrategies = createAppThunk("strategies/fetch", async (_: void, { rejectWithValue }) => {
  try {
    return await swingTradeApi.strategies();
  } catch (error) {
    return rejectWithValue(toProblem(error));
  }
});

/** Creates a strategy, or updates the one named by key. The list is reloaded: a new default changes another row. */
export const saveStrategy = createAppThunk(
  "strategies/save",
  async (
    arg: { key: null; body: CreateStrategyRequest } | { key: string; body: UpdateStrategyRequest },
    { dispatch, rejectWithValue },
  ) => {
    try {
      const saved =
        arg.key === null
          ? await swingTradeApi.createStrategy(arg.body)
          : await swingTradeApi.updateStrategy(arg.key, arg.body);
      await dispatch(fetchStrategies());
      return saved;
    } catch (error) {
      return rejectWithValue(toProblem(error));
    }
  },
);

const strategiesSlice = createSlice({
  name: "strategies",
  initialState,
  reducers: {},
  extraReducers: (builder) => {
    builder
      .addCase(fetchStrategies.pending, (state) => {
        state.status = "loading";
        state.error = null;
      })
      .addCase(fetchStrategies.fulfilled, (state, action) => {
        state.status = "succeeded";
        state.items = action.payload;
      })
      .addCase(fetchStrategies.rejected, (state, action) => {
        state.status = "failed";
        state.error = action.payload ?? toProblem(action.error);
      });
  },
});

export const strategiesSliceReducer = strategiesSlice.reducer;
