import { useEffect, useRef, useState } from "react";
import type { SizerResultDto } from "../../api/generated/types.gen";
import { swingTradeApi } from "../../api/swingTradeApi";
import { toProblem, type ApiProblem } from "../../api/problem";
import { parseDecimal } from "../../utils/decimal";

export interface SizerInput {
  ticker?: string;
  entry: string;
  stop: string;
  target: string;
  /** Strategy key; empty means the default strategy. */
  strategy?: string;
}

export interface SizerState {
  /** Entry is a positive number, and stop and target are too or are left to the strategy, so a calculation was requested. */
  ready: boolean;
  loading: boolean;
  result: SizerResultDto | null;
  problem: ApiProblem | null;
}

export const SIZER_DEBOUNCE_MS = 400;

/**
 * The live sizer: POST /sizer after a short pause whenever entry, stop and target are all valid numbers. Every figure
 * shown comes from the response; nothing is calculated here. Out-of-order responses are discarded.
 */
export function useSizer(input: SizerInput, debounceMs: number = SIZER_DEBOUNCE_MS): SizerState {
  const entry = parseDecimal(input.entry);
  const stop = parseDecimal(input.stop);
  const target = parseDecimal(input.target);
  const ticker = input.ticker?.trim().toUpperCase() || undefined;
  const strategy = input.strategy || undefined;
  // With a ticker, a blank stop or target is filled from the strategy's rule.
  const usable = (text: string, value: number | null) =>
    value !== null ? value > 0 : ticker !== undefined && text.trim() === "";
  const ready = entry !== null && entry > 0 && usable(input.stop, stop) && usable(input.target, target);

  const [state, setState] = useState<SizerState>({ ready: false, loading: false, result: null, problem: null });
  const sequence = useRef(0);

  useEffect(() => {
    const id = ++sequence.current;
    if (!ready) {
      setState({ ready: false, loading: false, result: null, problem: null });
      return;
    }
    setState((s) => ({ ...s, ready: true, loading: true, problem: null }));
    const timer = setTimeout(() => {
      swingTradeApi
        .size({ ticker, strategy, entry: entry!, stop: stop ?? undefined, target: target ?? undefined })
        .then((result) => {
          if (id === sequence.current) setState({ ready: true, loading: false, result, problem: null });
        })
        .catch((error: unknown) => {
          if (id === sequence.current)
            setState({ ready: true, loading: false, result: null, problem: toProblem(error) });
        });
    }, debounceMs);
    return () => clearTimeout(timer);
  }, [ready, entry, stop, target, ticker, strategy, debounceMs]);

  return state;
}
