import { appendFileSync, existsSync } from 'node:fs';

const control = process.env.ROADSTER_RADIO_OUTAGE_CONTROL;
if (process.env.ROADSTER_RADIO_OUTAGE_TEST !== '1' || !control) throw new Error('Run this fixture only with the isolated outage test');

const fixtureOrigin = 'https://outage-fixture.livekit.cloud';
const actualFetch = globalThis.fetch;
globalThis.fetch = (input, init) => {
  const url = new URL(input instanceof Request ? input.url : input);
  if (url.origin !== fixtureOrigin) return actualFetch(input, init);
  if (existsSync(control)) {
    appendFileSync(control + '.failures', url.pathname.split('/').at(-1) + '\n');
    return Promise.resolve(new Response('{}', { status: 503 }));
  }
  return Promise.resolve(new Response('{}'));
};
