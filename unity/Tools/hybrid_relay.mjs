// U1.2.2: only the transfer job can request a private release asset redirect.
// Bind the encrypted redirect to a single owner-dispatched run. No source in Actions artifacts.
import { createCipheriv, createDecipheriv, createECDH, hkdfSync, randomBytes, createHash } from 'node:crypto';
import { readFileSync, writeFileSync, unlinkSync } from 'node:fs';
import { join } from 'node:path';
import { execFileSync } from 'node:child_process';
import { setTimeout as sleep } from 'node:timers/promises';
import { fileURLToPath } from 'node:url';
import { strict as assert } from 'node:assert';

const api = 'https://api.github.com/repos/Albert-Gil/RoadsterRace';
const env = process.env;
const curve = 'prime256v1';
let stage = 'init';

function derive(pair, peer, context) {
  assert.equal(peer.length, 65);
  return hkdfSync('sha256', pair.computeSecret(peer), Buffer.from(context), 'u122-relay-v1', 32);
}

export function seal(receiver, url, context) {
  const sender = createECDH(curve);
  const pub = sender.generateKeys();
  const iv = randomBytes(12);
  const cipher = createCipheriv('aes-256-gcm', derive(sender, receiver, context), iv);
  return Buffer.concat([pub, iv, cipher.update(url, 'utf8'), cipher.final(), cipher.getAuthTag()]);
}

export function open(receiver, sealed, context) {
  assert.ok(sealed.length > 93 && sealed.length < 8192);
  const key = derive(receiver, sealed.subarray(0, 65), context);
  const decipher = createDecipheriv('aes-256-gcm', key, sealed.subarray(65, 77));
  decipher.setAuthTag(sealed.subarray(-16));
  return Buffer.concat([decipher.update(sealed.subarray(77, -16)), decipher.final()]).toString('utf8');
}

export function checkLocation(url) {
  const parsed = new URL(url);
  assert.equal(parsed.origin, 'https://release-assets.githubusercontent.com');
  assert.ok(!parsed.username && !parsed.password && !parsed.hash &&
    parsed.pathname.startsWith('/github-production-release-asset/') && parsed.searchParams.has('sig'));
}

async function github(path, accept = 'application/vnd.github+json') {
  const response = await fetch(api + path, { redirect: 'manual', signal: AbortSignal.timeout(30000),
    headers: { Authorization: 'Bearer ' + env.GH_TOKEN, Accept: accept } });
  if (response.status !== 302 && response.status !== 200) throw Object.assign(new Error('api'), { status: response.status });
  return response;
}

// OI-16: the peer download alone failed twice, within a second of the listing. Retry only that operation.
const peerAttempts = 3;
const peerPauseMs = 3000;

// Evidence is a fixed vocabulary: never the error text, a URL, a header or a token.
function cause(error) {
  if (error?.code === 'ERR_ASSERTION') return 'check';
  if (error?.status) return 'http-' + error.status;
  if (error?.name === 'TimeoutError' || error?.name === 'AbortError') return 'timeout';
  return error instanceof TypeError ? 'network' : 'error';
}

// Failed checks and authentication or authorization refusals are final; the digest is outside this operation.
const final = error => error?.code === 'ERR_ASSERTION' || error?.status === 401 || error?.status === 403;

async function download(id) {
  const reply = await github('/actions/artifacts/' + id + '/zip');
  assert.equal(reply.status, 302);
  const target = new URL(reply.headers.get('location'));
  assert.equal(target.protocol, 'https:');
  const data = await fetch(target, {redirect:'error', signal: AbortSignal.timeout(30000)});
  if (data.status !== 200) throw Object.assign(new Error('download'), { status: data.status });
  return Buffer.from(await data.arrayBuffer());
}

async function downloadWithRetry(run, id) {
  for (let attempt = 1; ; attempt++) {
    const tag = 'RELAY run=' + run + ' stage=peer-download attempt=' + attempt + '/' + peerAttempts;
    try {
      const zip = await download(id);
      if (attempt > 1) console.log(tag + ' outcome=ok');
      return zip;
    } catch (error) {
      const retry = attempt < peerAttempts && !final(error);
      console.log(tag + ' outcome=' + (retry ? 'retry' : 'fail') + ' cause=' + cause(error));
      if (!retry) throw error;
      await sleep(peerPauseMs);
    }
  }
}

// Only the other job on this exact run can create the immutable message. Never extract a ZIP to disk.
async function message(run, name) {
  stage = 'peer-discovery';
  for (let attempt = 0; attempt < 75; attempt++) {
    const list = await (await github('/actions/runs/' + run + '/artifacts?name=' + name)).json();
    if (!list.total_count) { await sleep(4000); continue; }
    assert.equal(list.total_count, 1);
    const item = list.artifacts[0];
    assert.ok(item.name === name && !item.expired && item.size_in_bytes <= 16384 && Number.isSafeInteger(item.id));
    stage = 'peer-download';
    const zip = await downloadWithRetry(run, item.id);
    stage = 'peer-integrity';
    assert.ok(zip.length <= 16384);
    assert.equal('sha256:' + createHash('sha256').update(zip).digest('hex'), item.digest);
    const path = join(env.RUNNER_TEMP, 'peer.zip');
    writeFileSync(path, zip, {flag:'wx', mode:0o600});
    return execFileSync('/usr/bin/unzip', ['-p', path, name],
      {maxBuffer:16384, stdio:['ignore','pipe','ignore']});
  }
  throw new Error('timeout');
}

async function main(mode) {
  const {GITHUB_RUN_ID:run, RUNNER_TEMP:dir, ASSET:asset, GITHUB_SHA:commit, DIGEST:sha} = env;
  assert.ok(/^\d+$/.test(run) && /^[1-9]\d{0,18}$/.test(asset) && env.GITHUB_RUN_ATTEMPT === '1');
  const context = [run, commit, asset, sha].join(':');
  const secret = join(dir, 'receiver.private');
  const write = (name, data) => writeFileSync(join(dir, name), data, {mode:0o600, flag:'wx'});
  const pair = createECDH(curve);
  if (mode === 'prepare') {
    write('receiver.pub', pair.generateKeys());
    write('receiver.private', pair.getPrivateKey());
  } else if (mode === 'transfer') {
    const pub = await message(run, 'receiver.pub');
    stage = 'draft-redirect';
    const reply = await github('/releases/assets/' + asset, 'application/octet-stream');
    assert.equal(reply.status, 302);
    const url = reply.headers.get('location');
    stage = 'seal';
    checkLocation(url);
    write('delivery.sealed', seal(pub, url, context));
  } else {
    assert.equal(mode, 'receive');
    pair.setPrivateKey(readFileSync(secret));
    unlinkSync(secret);
    const envelope = await message(run, 'delivery.sealed');
    stage = 'unseal';
    const url = open(pair, envelope, context);
    checkLocation(url);
    stage = 'download';
    const reply = await fetch(url, {redirect:'error', signal:AbortSignal.timeout(240000)});
    assert.equal(reply.status, 200);
    const size = Number(reply.headers.get('content-length'));
    assert.ok(size > 0 && size <= (sha ? 1024 ** 3 : 1024));
    const bytes = Buffer.from(await reply.arrayBuffer());
    stage = 'digest';
    assert.equal(bytes.length, size);
    if (!sha) {
      assert.ok(bytes.equals(Buffer.from('RoadsterRace U1.2.2 transport check\n')));
    } else {
      assert.equal(createHash('sha256').update(bytes).digest('hex'), sha);
      write('export.zip', bytes);
    }
  }
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  main(process.argv[2]).catch(() => {
    console.log('FAIL stage=' + stage + ' exit=1');
    process.exitCode = 1;
  });
}
