import { federation } from "@module-federation/vite";
import { shared } from "@spydersoft/homelens-sdk/federation";
import tailwindcss from "@tailwindcss/vite";
import react from "@vitejs/plugin-react";
import { defineConfig } from "vite";

// The settings of HomeLens's plugins/vite.remote.mjs, with its widgets. The name is the plugin's id.
export default defineConfig(({ command, mode }) => ({
  // Relative in builds: the host decides where a plugin's files are served from.
  base: command === "build" ? "./" : "/",
  plugins: [
    mode !== "test" &&
      federation({
        name: "swing-trade",
        filename: "remoteEntry.js",
        manifest: true,
        exposes: {
          "./trades": "./src/Trades.tsx",
          "./chart": "./src/TradeChart.tsx",
          "./holdings": "./src/Holdings.tsx",
          "./watchlist": "./src/Watchlist.tsx",
        },
        shared,
        dts: false,
      }),
    react(),
    tailwindcss(),
  ],
  // The SDK copy in .sdk must use this project's React, not look for its own.
  resolve: { dedupe: ["react", "react-dom"] },
  server: { port: 5390 },
  build: { target: "es2023", cssTarget: "safari15" },
}));
