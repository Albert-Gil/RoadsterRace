import { createServer, connect, type Server, type Socket } from 'node:net';

/**
 * A TCP proxy that delays each direction by half the round trip, plus uniform jitter, while
 * keeping byte order (as TCP would). Used to run real browsers against the room server under
 * 0-250 ms round trips without touching the game or server code.
 */
export async function latencyProxy(targetPort: number, rttMs: number, jitterMs = 0): Promise<{ port: number; close: () => Promise<void> }> {
  const sockets = new Set<Socket>();
  // One ordered queue per direction drained by a single timer. (Scheduling every chunk with its own setTimeout could
  // reorder bytes: timers expire against the event loop's cached clock, so a later chunk could get a 1 ms shorter
  // timer and overtake the one before it — e.g. the first WebSocket frame overtaking the 101 handshake.)
  const pipe = (from: Socket, to: Socket) => {
    const queue: { at: number; chunk: Buffer }[] = [];
    let timer: ReturnType<typeof setTimeout> | undefined, closing = false;
    const drain = () => {
      timer = undefined;
      const now = Date.now();
      while (queue.length && queue[0].at <= now) { const { chunk } = queue.shift()!; if (!to.destroyed) to.write(chunk); }
      if (queue.length) timer = setTimeout(drain, queue[0].at - now);
      else if (closing) to.destroy();
    };
    from.on('data', (chunk: Buffer) => {
      const delay = Math.max(0, rttMs / 2 + (Math.random() * 2 - 1) * jitterMs);
      queue.push({ at: Math.max(queue.at(-1)?.at ?? 0, Date.now() + delay), chunk });
      if (!timer) timer = setTimeout(drain, Math.max(0, queue[0].at - Date.now()));
    });
    from.on('close', () => { closing = true; if (!timer && !queue.length) to.destroy(); });
    from.on('error', () => to.destroy());
  };
  const server: Server = createServer(client => {
    const upstream = connect(targetPort, '127.0.0.1');
    for (const s of [client, upstream]) sockets.add(s);
    pipe(client, upstream); pipe(upstream, client);
  });
  await new Promise<void>(resolve => server.listen(0, '127.0.0.1', resolve));
  const port = (server.address() as { port: number }).port;
  return { port, close: () => new Promise(resolve => { sockets.forEach(s => s.destroy()); server.close(() => resolve()); }) };
}
