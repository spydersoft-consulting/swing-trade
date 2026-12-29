import { useEffect } from "react";
import { useAppDispatch, useAppSelector } from "../../store/hooks";
import { fetchStrategies } from "../../store/slices/strategiesSlice";

/** The strategies, loaded when the screen opens. */
export function useStrategies() {
  const dispatch = useAppDispatch();
  const items = useAppSelector((s) => s.strategies.items);

  useEffect(() => {
    void dispatch(fetchStrategies());
  }, [dispatch]);

  return { strategies: items, defaultKey: items.find((s) => s.isDefault)?.key ?? "" };
}
