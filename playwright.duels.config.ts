import { defineConfig } from '@playwright/test';
import base from './playwright.config';
const gamePort=process.env.DUEL_GAME_PORT||'5261', roomPort=process.env.DUEL_ROOM_PORT||'2661';
const game='http://127.0.0.1:'+gamePort, rooms='http://127.0.0.1:'+roomPort;
const stagingVoice=process.env.ROADSTER_LIVE_VOICE_STAGING==='1';
const liveVoice=stagingVoice||process.env.ROADSTER_LIVE_VOICE_TEST==='1';
export default defineConfig({
  ...base,testDir:'./tests/duels',timeout:240000,
  use:{...base.use,baseURL:game,viewport:{width:960,height:640},...(liveVoice?{
    permissions:['microphone'],
    launchOptions:{...base.use?.launchOptions,args:[...(base.use?.launchOptions?.args??[]),'--use-fake-device-for-media-stream','--use-fake-ui-for-media-stream']},
  }:{})},
  // Staging uses the real Cloud-enabled room server and the isolated client build for the drawing helpers.
  webServer:[
    ...(stagingVoice?[]:[{command:'node node_modules/vite/bin/vite.js build --config server/vite.config.ts && node dist-server/index.js',env:{PORT:roomPort,DUEL_EXTRA_VENUES:'san-diego-fleet,snowy-tahoe,capitan-yosemite,lax',CUP_MEMORY:'1',DUEL_MAX_SEATS:'6',DUEL_DRAWING_SECONDS:'180',DUEL_TEST_SERVER:'1',DUEL_MAX_ROOMS:'8',DUEL_CAPACITY:'100',VOICE_PROVIDER:liveVoice?'livekit':'off'},url:rooms+'/health',timeout:60000}]),
    {command:'node node_modules/vite/bin/vite.js build --config tests/duels/vite.config.ts && node node_modules/vite/bin/vite.js preview --config tests/duels/vite.config.ts --host 127.0.0.1 --port '+gamePort+' --strictPort',env:{VITE_DUEL_SERVER:stagingVoice?'https://roadster-race-radio-test.onrender.com':rooms},url:game,timeout:120000},
  ],
});
