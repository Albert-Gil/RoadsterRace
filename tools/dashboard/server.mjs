import http from 'node:http';
import { readFile } from 'node:fs/promises';
import { readLocal, refreshGithub, sources, root } from './data.mjs';
const port = Number(process.env.ROADSTER_DASHBOARD_PORT || 4178);
const assets = new Map([['/', ['index.html','text/html']], ['/app.js',['app.js','text/javascript']], ['/style.css',['style.css','text/css']]]);
const server = http.createServer(async (req,res) => {
  try {
    const url = new URL(req.url, 'http://localhost');
    if (req.method !== 'GET') { res.writeHead(405).end(); return; }
    if (url.pathname === '/api/refresh') {
      const [local, github] = await Promise.all([readLocal(), refreshGithub()]);
      res.writeHead(200, {'Content-Type':'application/json','Cache-Control':'no-store'}).end(JSON.stringify({local,github,refreshedAt:new Date().toISOString()})); return;
    }
    if (url.pathname === '/source') {
      const path = url.searchParams.get('path'); if (!sources.includes(path)) { res.writeHead(404).end(); return; }
      const text = await readFile(new URL(path, root), 'utf8'); res.writeHead(200, {'Content-Type':'text/plain; charset=utf-8','X-Content-Type-Options':'nosniff'}).end(text); return;
    }
    const asset = assets.get(url.pathname); if (!asset) { res.writeHead(404).end(); return; }
    res.writeHead(200, {'Content-Type':`${asset[1]}; charset=utf-8`,'Cache-Control':'no-store','X-Content-Type-Options':'nosniff'}).end(await readFile(new URL(asset[0], import.meta.url)));
  } catch(e) { res.writeHead(500, {'Content-Type':'text/plain'}).end(e.message); }
});
server.listen(port, '127.0.0.1', () => console.log(`Dashboard: http://127.0.0.1:${port}`));
