import { defineConfig } from "vite";
import react from "@vitejs/plugin-react";
import tailwindcss from "@tailwindcss/vite";

export default defineConfig({
  plugins: [react(), tailwindcss()],
  server: {
    proxy: {
      "/api": "http://localhost:5080",
      // Ürün görselleri backend'den sunuluyor (Program.cs → UseStaticFiles)
      "/media": "http://localhost:5080",
    },
  },
});