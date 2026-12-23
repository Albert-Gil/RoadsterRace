// Makes the sounds of the Unity game (U3.2.3) in unity/Assets/RoadsterRace/Art/Audio/Resources/Audio:
// - The 21 recordings of public/audio, decoded without the silence that MP3 adds. Unity keeps that silence: 33 ms before every
//   sound and a gap of 60 ms in every loop. Long stereo files become Ogg Vorbis, the others WAV.
// - The web's synthesized sounds that have no recording, by the web's own code: synthCue and noiseBuffer from
//   src/presentation/audio.ts, run by Chrome's offline audio engine.
// It also prints how much the web's compressor changes the level of quiet and loud sounds, because Unity has none here.
//
// From the repository root, with ffmpeg on the path: node dotnet/RoadsterRace.Game.Tests/WebAudio/record.mjs
import { createRequire, stripTypeScriptTypes } from 'node:module';
import { execFileSync } from 'node:child_process';
import { readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
const { chromium } = createRequire(new URL('../../../package.json', import.meta.url))('playwright');

const out = new URL('../../../unity/Assets/RoadsterRace/Art/Audio/Resources/Audio/', import.meta.url);
const recordings = new URL('../../../public/audio/', import.meta.url);
for (const file of readdirSync(recordings).filter(f => f.endsWith('.mp3'))) {
  const name = file.slice(0, -4), long = ['menu_background', 'coastal_launch', 'launchsite', 'golden_gate', 'santa_monica'].includes(name);
  execFileSync('ffmpeg', ['-v', 'error', '-y', '-i', fileURLToPath(new URL(file, recordings)), '-map_metadata', '-1', '-fflags', '+bitexact', '-flags:a', '+bitexact',
    ...long ? ['-c:a', 'libvorbis', '-q:a', '7'] : ['-c:a', 'pcm_s16le'], fileURLToPath(new URL(`${name}.${long ? 'ogg' : 'wav'}`, out))]);
}

const source = readFileSync(new URL('../../../src/presentation/audio.ts', import.meta.url), 'utf8');
const synth = stripTypeScriptTypes(source.slice(source.indexOf('function noiseBuffer'), source.indexOf('type Voice =')).replace('export function', 'function'));
// Seconds, a little more than each sound lasts.
const cues = { drift: .25, scrape: .16, takeoff: .25, lap: .46, ready: .31, 'clock-tick': .1, 'clock-final': .22 };

const browser = await chromium.launch({ executablePath: process.env.CHROME_PATH ?? 'C:/Program Files/Google/Chrome/Application/chrome.exe' });
const page = await browser.newPage();
const { sounds, levels } = await page.evaluate(async ({ synth, cues }) => {
  const { noiseBuffer, synthCue } = new Function(`${synth}; return { noiseBuffer, synthCue };`)();
  const rate = 44100, sounds = {}, render = async (seconds, build) => { const c = new OfflineAudioContext(1, Math.ceil(seconds * rate), rate); build(c); return Array.from((await c.startRendering()).getChannelData(0)); };
  for (const [cue, seconds] of Object.entries(cues)) sounds[cue.replace('-', '_')] = await render(seconds, c => synthCue(c, c.destination, cue, 0));
  // The canyon wind of createVoices and mix: two seconds of looped noise through a 380 Hz low-pass. The second turn has no
  // filter start-up, so it loops without a seam.
  sounds.canyon_wind = (await render(4, c => {
    const wind = c.createBufferSource(), filter = c.createBiquadFilter(); wind.buffer = noiseBuffer(c); wind.loop = true;
    filter.type = 'lowpass'; filter.frequency.value = 380; filter.Q.value = .4; wind.connect(filter).connect(c.destination); wind.start();
  })).slice(rate * 2);
  const levels = {};
  for (const level of [.02, .05, .1, .2, .4, .8]) {
    const rms = async compressed => { const d = (await render(1, c => {
      const tone = c.createOscillator(), gain = c.createGain(); gain.gain.value = level; tone.frequency.value = 440; tone.connect(gain); tone.start();
      if (!compressed) { gain.connect(c.destination); return; }
      const compressor = c.createDynamicsCompressor(); compressor.threshold.value = -14; compressor.knee.value = 12; compressor.ratio.value = 4; gain.connect(compressor).connect(c.destination);
    })).slice(rate / 2); return Math.sqrt(d.reduce((s, v) => s + v * v, 0) / d.length); };
    levels[level] = (await rms(true) / await rms(false)).toFixed(3);
  }
  return { sounds, levels };
}, { synth, cues });
await browser.close();
for (const [name, data] of Object.entries(sounds)) {
  const bytes = Buffer.alloc(44 + data.length * 2);
  bytes.write('RIFF', 0); bytes.writeUInt32LE(36 + data.length * 2, 4); bytes.write('WAVEfmt ', 8); bytes.writeUInt32LE(16, 16); bytes.writeUInt16LE(1, 20); bytes.writeUInt16LE(1, 22);
  bytes.writeUInt32LE(44100, 24); bytes.writeUInt32LE(88200, 28); bytes.writeUInt16LE(2, 32); bytes.writeUInt16LE(16, 34); bytes.write('data', 36); bytes.writeUInt32LE(data.length * 2, 40);
  data.forEach((v, i) => bytes.writeInt16LE(Math.round(Math.max(-1, Math.min(1, v)) * 32767), 44 + i * 2));
  writeFileSync(fileURLToPath(new URL(`${name}.wav`, out)), bytes);
  console.log(name, (data.length / 44100).toFixed(2), 's, peak', Math.max(...data.map(Math.abs)).toFixed(3), 'last', Math.abs(data.at(-1)).toFixed(4));
}
console.log('compressor gain by level', levels);
