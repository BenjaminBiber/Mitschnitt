// Liefert die Messseite für die 3D-Animationen aus: wwwroot unverändert unter /, die Seite selbst unter /messung/.
// Aufruf: node tools/3d-messung/server.mjs [Port]
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";

const here = path.dirname(fileURLToPath(import.meta.url));
const root = path.resolve(here, "../../src/Mitschnitt.App/Web/wwwroot"), port = Number(process.argv[2] ?? 4712);
const types = { ".html": "text/html; charset=utf-8", ".js": "text/javascript; charset=utf-8", ".css": "text/css; charset=utf-8", ".woff2": "font/woff2", ".jpg": "image/jpeg", ".svg": "image/svg+xml" };

http.createServer((request, response) => {
  const url = decodeURIComponent(new URL(request.url, "http://localhost").pathname);
  if (url === "/") { response.writeHead(302, { location: "/messung/" }).end(); return; }
  const file = url === "/messung/" ? path.join(here, "index.html") : path.join(root, url);
  if (file !== path.join(here, "index.html") && !file.startsWith(root + path.sep)) { response.writeHead(403).end(); return; }
  fs.readFile(file, (error, data) => {
    if (error) { response.writeHead(404).end("Nicht gefunden"); return; }
    response.writeHead(200, { "content-type": types[path.extname(file)] ?? "application/octet-stream", "cache-control": "no-store" }).end(data);
  });
}).listen(port, "127.0.0.1", () => console.log(`3D-Messung: http://localhost:${port}/messung/`));
