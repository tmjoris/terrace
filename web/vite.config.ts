import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";

export default defineConfig({
  plugins: [react()],
  server: {
    port: 5174,
    // Forward API calls to the C# backend in development; in production both are served from one origin.
    proxy: { "/api": "http://localhost:5090" },
  },
});
