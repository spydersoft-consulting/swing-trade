import "@spydersoft/homelens-sdk/themes.css";
import { createRoot } from "react-dom/client";
import Holdings from "./Holdings";
import TradeChart from "./TradeChart";
import Trades from "./Trades";
import Watchlist from "./Watchlist";
import { data } from "./testData";

createRoot(document.getElementById("root")!).render(
  <div className="grid grid-cols-2 gap-4">
    <Trades data={data} interactive settings={{}} />
    <TradeChart data={data} settings={{ ticker: "BBB" }} />
    <Holdings data={data} />
    <Watchlist data={data} />
  </div>,
);
