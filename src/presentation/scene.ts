import { applyCloudShadows } from './cloud-shadows';
import { installVenueLight, setVenueLightEnabled } from './venue-light';
import { LapGhost } from './lap-ghost';
import type { ReplayFrame } from '../core/lap-replay';
import { drawingRay, roadHeight,terrainElevation } from '../core/elevation';
import {deckPlanningHeight} from '../core/decks';
import { hiddenTerrainRoadPoints,terrainDrawingOcclusion } from './terrain-framing';
import { roadEdges } from '../core/road-geometry';
import type { AbstractEngine } from '@babylonjs/core/Engines/abstractEngine';
import { createWebGLEngine, rendererName } from './engine';
import { Camera } from '@babylonjs/core/Cameras/camera';
import { RACE_CAMERA, followPose, poseOf, sharedPose, smoothPose, spanForDistance, type RacePose, type Vec3 } from './race-camera';
import { FreeCamera } from '@babylonjs/core/Cameras/freeCamera';
import { Color3, Color4 } from '@babylonjs/core/Maths/math.color';
import { Vector2, Vector3, Matrix } from '@babylonjs/core/Maths/math.vector';
import { Viewport } from '@babylonjs/core/Maths/math.viewport';
import { ImageProcessingConfiguration } from '@babylonjs/core/Materials/imageProcessingConfiguration';
import { HemisphericLight } from '@babylonjs/core/Lights/hemisphericLight';
import { DirectionalLight } from '@babylonjs/core/Lights/directionalLight';
import { ShadowGenerator } from '@babylonjs/core/Lights/Shadows/shadowGenerator';
import { StaticShadowCache } from './static-shadows';
import { GlowLayer } from '@babylonjs/core/Layers/glowLayer';
import { Mesh } from '@babylonjs/core/Meshes/mesh';
import '@babylonjs/core/Meshes/instancedMesh';
import type { InstancedMesh } from '@babylonjs/core/Meshes/instancedMesh';
import { MeshBuilder } from '@babylonjs/core/Meshes/meshBuilder';
import { VertexBuffer } from '@babylonjs/core/Buffers/buffer';
import { VertexData } from '@babylonjs/core/Meshes/mesh.vertexData';
import { startZoneAppearance, startZoneTriangles, type Triangle } from './start-zone';
import { StandardMaterial } from '@babylonjs/core/Materials/standardMaterial';
import { Texture } from '@babylonjs/core/Materials/Textures/texture';
import { Scene } from '@babylonjs/core/scene';
import type { SceneInstrumentation } from '@babylonjs/core/Instrumentation/sceneInstrumentation';
import type { AbstractMesh } from '@babylonjs/core/Meshes/abstractMesh';
import type { BaseTexture } from '@babylonjs/core/Materials/Textures/baseTexture';
import type { CubeTexture } from '@babylonjs/core/Materials/Textures/cubeTexture';
import '@babylonjs/core/Culling/ray';
import { distance, mix, modulo } from '../core/geometry';
import { pavedHopLanes } from './lanes';
import { drawingStart, drawingStartBounds, startGate, gatePoint, trimDrawing } from '../core/start-finish';
import { bridgeAt } from '../core/bridge';
import { gestureSpeeds } from '../core/route';
import { prepareDrawingSamples } from '../core/drawing-pace';
import type { CompiledRoute, DrawSample, DrawingTrim, Point, TrackDefinition } from '../core/types';
import type { PresentationTheme } from './themes';
import { sceneTuning, sceneryTheme, sceneryLighting, nightAppearance, graphicsTiers, venueSkies, venueSunDirections, colorGrade, raceSurfaceArt, type GraphicsLevel } from './themes';
import { ColorCurves } from '@babylonjs/core/Materials/colorCurves';
import { applyAutomaticStepDown, automaticStartLevel, automaticStepDownPending, automaticTierChanges, FrameGovernor, renderPixelRatio, requestAutomaticStepDown, resolveGraphics, selectGraphicsChoice, type GraphicsChoice } from './graphics';
import { frameKindFor, RaceSampler, type FrameKind, type RaceFrameSample } from './race-sampler';
import { applySurfaceFinishes, SurfaceDetailPlugin } from './surface-detail';
import { PostEffects } from './post-processing';
import { visualAssets } from './assets';
import { assetUrl } from './urls';
import { VehicleView } from './vehicle';
import { buildScenery, type SceneryRuntime } from './scenery';
import type { SceneryId } from '../content/circuits';
import { yosemiteAppearance, fleetCamera, laxAppearance, laxFramingAppearance, sectorDrawingAppearance } from './themes';
import { surfaceTexture } from './textures';
import { createReflectionSky, loadSky } from './environment';
import { PaceLine } from './pace-line';
import { LivePaceLine } from './live-pace-line';
import { jumpCoordinates, flightGravity, FLIGHT_RULES } from '../core/support';
import { RULES } from '../core/simulation';
import { planningHeight } from './planning-height';
import { JumpFeedback } from './jump-feedback';

interface CameraFrame{away:Vector3;right:Vector3;up:Vector3;cx:number;cy:number;rx:number;ry:number;tangent:number;aspect:number;distance:number;center:Vector3;height:(p:Point)=>number}

export type { RaceFrameSample } from './race-sampler';
export class GameScene {
  private overviewFits = new Map<string, {position:Vector3;target:Vector3;distance:number;frame:CameraFrame}>();
  /** Overview orientation and safe rectangle from the last fit; sector zoom reuses them. */
  private cameraFrame?:CameraFrame;
  /** Phone drawing: the road of the current sector (plus the line's end) that the camera frames. */
  private drawingFocus:{course:Point[];anchors:Point[];zoom:number}|null=null;
  private cameraTween?:{fromPos:Vector3;fromTarget:Vector3;toPos:Vector3;toTarget:Vector3;distance:number;start:number;duration:number};
  private continueHandle?:Mesh;
  /** True while the drawing camera glides between sectors; drawing input waits. */
  /** A finger that catches the moving continuation handle owns the camera until release. */
  holdDrawingView() { this.cameraTween = undefined; }
  /** CAM-04.2: the dynamic race camera's smoothed pose while racing (undefined: the fixed course view). */
  private racePose?:RacePose;
  private readonly racePosition=new Vector3();private readonly raceTarget=new Vector3();
  /** Spans the race camera may show (m): the minimum, and the whole course. */
  raceSpanLimits(){const f=this.cameraFrame;return f?{min:Math.min(RACE_CAMERA.minSpanM,spanForDistance(f,f.distance)),max:spanForDistance(f,f.distance)}:{min:RACE_CAMERA.minSpanM,max:RACE_CAMERA.minSpanM};}
  /** Whether the race camera currently differs from the fixed course view (tests and diagnostics). */
  get raceCameraActive(){return !!this.racePose;}
  /**
   * CAM-03 / CAM-02: aim the race camera this frame. `follow` keeps one car (with a look-ahead) at `span` metres
   * across; `shared` frames every point. null (or any phase other than racing) returns smoothly to the course view.
   * Presentation only: it reads drawn positions and never touches race state.
   */
  setRaceCamera(goal:{mode:'follow';car:Vec3;velocity:{x:number;z:number};span:number}|{mode:'shared';points:readonly Vec3[]}|null,dtMs:number){
    const f=this.cameraFrame;
    if(!goal||!f||this.layoutMode!=='racing'){
      if(this.racePose&&f&&this.layoutMode==='racing'){
        // Glide back to the whole course (the finish, or Follow turned off) instead of cutting.
        const fit=poseOf(f,{center:f.center,distance:f.distance});
        this.cameraTween=this.reducedMotion.matches?undefined:{fromPos:this.camera.position.clone(),fromTarget:this.camera.getTarget().clone(),toPos:new Vector3(fit.position.x,fit.position.y,fit.position.z),toTarget:new Vector3(fit.target.x,fit.target.y,fit.target.z),distance:f.distance,start:performance.now(),duration:700};
        if(!this.cameraTween)this.applyCameraFit(new Vector3(fit.position.x,fit.position.y,fit.position.z),new Vector3(fit.target.x,fit.target.y,fit.target.z),f.distance);
      }
      this.racePose=undefined;return;
    }
    this.cameraTween=undefined;
    const goalPose=goal.mode==='follow'?followPose(f,goal.car,goal.velocity,goal.span):sharedPose(f,goal.points);
    this.racePose=smoothPose(this.racePose??{center:{x:f.center.x,y:f.center.y,z:f.center.z},distance:f.distance},goalPose,dtMs,goal.mode==='shared');
    this.applyRacePose();
  }
  private applyRacePose(){
    const f=this.cameraFrame,pose=this.racePose;
    if(!f||!pose||this.layoutMode!=='racing')return false;
    const {position,target}=poseOf(f,pose);
    this.camera.minZ=Math.max(1,pose.distance/100);this.camera.maxZ=Math.max(1000,f.distance+600);
    this.racePosition.set(position.x,position.y,position.z);this.raceTarget.set(target.x,target.y,target.z);
    this.camera.position.copyFrom(this.racePosition);this.camera.setTarget(this.raceTarget);
    return true;
  }
  get cameraMoving(){return !!this.cameraTween;}
  /** Sector-view glides started so far (diagnostics and tests: a slow frame can start and finish one unseen). */
  cameraGlides=0;
  readonly engine: AbstractEngine;
  readonly scene: Scene;
  readonly camera: FreeCamera;
  readonly vehicle: VehicleView;
  private lapGhost: LapGhost;
  get groundSurface(){return this.sceneryRuntime?.groundSurface;}
  setGhost(pose:ReplayFrame|null){this.lapGhost.update(pose);}
  readonly vehicles: VehicleView[] = [];
  private materials = new Map<string, StandardMaterial>();
  private lines: PaceLine[] = [];
  private ignoredLines: PaceLine[] = [];
  private approach: Mesh;
  private startFill: Mesh;
  private errorLine?: PaceLine;
  private activePlayer: number | null = null;
  private driverColors?: string[];
  private marker: Mesh;
  private errorMarker: Mesh;
  /** Amber rings at automatic ramps whose drawn approach is too slow (preview guidance only). */
  private rampWarning: Mesh;
  private rampWarningRings: InstancedMesh[] = [];
  /** During a race, a ring at the support-ship lip on your own shortcut: press Hop here. */
  private hopCue: Mesh;
  private theme: PresentationTheme;
  private roadMaterial: StandardMaterial;
  private terrainMaterial: StandardMaterial;
  private light: DirectionalLight;
  private vehicleFill?: HemisphericLight;
  private sceneryRuntime: SceneryRuntime;
  private jumpFeedback: JumpFeedback;
  feedback(point: Point, splash: boolean) { this.jumpFeedback.emit(point, splash); }
  private shadows: ShadowGenerator;
  private shadowCasters = new Set<AbstractMesh>();
  private dynamicCasters = new Set<AbstractMesh>();
  private shadowCache?: StaticShadowCache;
  private proceduralSky: BaseTexture;
  private sky: CubeTexture | null = null;
  private skyFailed = false;
  private post: PostEffects;
  private governor = new FrameGovernor();
  /** Recent rendered frame intervals (ms) and Auto step-downs this session, for the Settings readout (plan B28). */
  private recentFrames: number[] = [];
  private stepDowns = 0;
  /** Frames of the race in progress (countdown to Results), for the race-scoped snapshot in Settings (plan §6.2, B28b). */
  private raceSample?: RaceSampler;
  /** Set by a visibility change (app or tab backgrounded, phone locked); the next interval spans it. */
  private interrupted = false;
  private readonly markInterrupted = () => { this.interrupted = true; };
  /** The app phase's sampling class (set by the app; coaching and pauses are not racing). */
  private sampleKind: FrameKind = 'other';
  private lastFrame = 0;
  private renderedOnce = false;
  /** The tier currently rendered; `graphicsChoice` is the player's setting (auto or fixed). */
  graphicsLevel: GraphicsLevel = 'medium';
  private graphicsChoice: GraphicsChoice = 'auto';
  /** Called after the automatic tier steps down, so menus can show the new level. */
  onGraphicsChange?: (level: GraphicsLevel) => void;
  private reducedMotion = window.matchMedia('(prefers-reduced-motion: reduce)');
  private layoutMode = 'welcome';
  private canvasResizeObserver: ResizeObserver;
  /** Development metric: the camera's projection aspect against the canvas's CSS and render aspect (rotation regressions). */
  get projectionMetrics() {
    const rect = this.canvas.getBoundingClientRect(), viewport = this.camera.viewport, projection = this.scene.getProjectionMatrix().m;
    return { cssWidth: rect.width, cssHeight: rect.height, renderWidth: this.engine.getRenderWidth(true), renderHeight: this.engine.getRenderHeight(true), aspect: projection[5] / projection[0], expectedAspect: rect.width * viewport.width / (rect.height * viewport.height) };
  }
  ready = false;
  /** Development metric: draw calls of the last frame, via public instrumentation. Always 0 in production. */
  drawCalls = 0;
  private instrumentation?: SceneInstrumentation;
  constructor(readonly canvas: HTMLCanvasElement, readonly track: TrackDefinition, theme: PresentationTheme, readonly scenery: SceneryId = 'coastal', engine?: AbstractEngine, graphics: GraphicsChoice = 'auto') {
    theme = sceneryTheme(theme, scenery);
    this.theme = theme;
    this.engine = engine ?? createWebGLEngine(canvas);
    this.graphicsChoice = graphics; this.graphicsLevel = resolveGraphics(graphics, rendererName(this.engine));
    this.engine.setHardwareScalingLevel(1 / Math.min(window.devicePixelRatio || 1, graphicsTiers[this.graphicsLevel].maxPixelRatio));
    this.scene = new Scene(this.engine);
    document.addEventListener('visibilitychange', this.markInterrupted); window.addEventListener('pageshow', this.markInterrupted);
    this.scene.skipPointerMovePicking = true; this.scene.skipPointerDownPicking = true; this.scene.skipPointerUpPicking = true;
    this.scene.imageProcessingConfiguration.toneMappingEnabled = true;
    this.scene.imageProcessingConfiguration.toneMappingType = ImageProcessingConfiguration.TONEMAPPING_ACES;
    this.scene.imageProcessingConfiguration.exposure = sceneTuning.grading.exposure;
    this.scene.imageProcessingConfiguration.contrast = sceneTuning.grading.contrast;
    this.camera = new FreeCamera('fixed-race-camera', new Vector3(0, 140, -140), this.scene);
    this.camera.mode = Camera.PERSPECTIVE_CAMERA; this.camera.fov = track.terrain?sceneTuning.camera.terrainVerticalFov:sceneTuning.camera.verticalFov; this.camera.setTarget(Vector3.Zero()); this.camera.minZ = 1; this.camera.maxZ = 1000;
    this.proceduralSky = createReflectionSky(this.scene); this.scene.environmentTexture = this.proceduralSky; this.scene.environmentIntensity = 0.85;
    const lighting = sceneryLighting[scenery];
    const ambient = new HemisphericLight('ambient', new Vector3(0, 1, 0), this.scene); ambient.intensity = sceneTuning.lighting.ambient; ambient.diffuse = Color3.FromHexString(lighting.ambient); ambient.groundColor = Color3.FromHexString(lighting.ground);
    if(scenery==='night-city')ambient.intensity=nightAppearance.ambientIntensity;
    if(scenery==='night-city'){
      this.vehicleFill=new HemisphericLight('night-car-fill',new Vector3(0,1,0),this.scene);
      this.vehicleFill.intensity=nightAppearance.vehicleFill;
      this.vehicleFill.setEnabled(false);
    }
    const sunDirection = new Vector3(...venueSunDirections[scenery]).normalize();
    this.light = new DirectionalLight('sun', sunDirection, this.scene); this.light.position.copyFrom(sunDirection.scale(-153)); this.light.diffuse = Color3.FromHexString(lighting.sun);
    this.light.shadowFrustumSize = scenery === 'coastal' ? 210 : track.id==='canyon-south-rim' ? 330 : 250; this.light.shadowMinZ = 1; this.light.shadowMaxZ = 350; this.light.autoUpdateExtends = false;
    this.shadows = this.createShadows();
    const mat = (role: string, color: string) => { const m = new StandardMaterial(role, this.scene); m.diffuseColor = Color3.FromHexString(color); m.specularColor.setAll(0.04); m.backFaceCulling = false; this.materials.set(role, m); return m; };
    this.sceneryRuntime = buildScenery(scenery, this.scene, track, theme, this.materials);
    this.terrainMaterial = this.materials.get('terrain')!;
    const p = track.centerline, n = p.length - 1;
    const white = mat('curb', theme.scene.curb), accent = mat('accent', '#b32a35');
    if(track.sections||track.terrain){this.roadMaterial=this.materials.get('asphalt')!;}else{
    const shoulder = mat('shoulder', theme.scene.shoulder);
    if (track.supports) { /* Authored pier surfaces replace unsupported sand shoulders. */ }
    else if (!track.bridges?.length) this.ribbon('road-shoulder', track.centerline, track.roadWidth + 2.5, 0.04).material = shoulder;
    else { let run: Point[] = []; for (const p of track.centerline) { if (bridgeAt(p, track)) { if (run.length > 1) this.openRibbon('road-shoulder', run, track.roadWidth + 2.5, 0.04).material = shoulder; run = []; } else run.push(p); } if (run.length > 1) this.openRibbon('road-shoulder', run, track.roadWidth + 2.5, 0.04).material = shoulder; }
    this.ribbon('asphalt', track.centerline, track.roadWidth, 0.10).material = this.roadMaterial = mat('asphalt', theme.scene.asphalt);
    for (const shortcut of pavedHopLanes(track)) {
      this.openRibbon('service-lane-shoulder', shortcut.branch, shortcut.width + 2.5, 0.04).material = shoulder;
      this.openRibbon('service-lane-asphalt', shortcut.branch, shortcut.width, 0.1).material = this.roadMaterial;
    }
    for (const jump of track.jumps ?? []) {
      this.openRibbon('jump-approach-asphalt', [...jump.branch.filter(p=>jumpCoordinates(p,jump).along<0), jump.from], jump.width, 0.1).material = this.roadMaterial;
      this.openRibbon('jump-landing-asphalt', [{ x: jump.from.x + jump.forward.x * (jump.rampLength + jump.gap), z: jump.from.z + jump.forward.z * (jump.rampLength + jump.gap) }, jump.branch.at(-1)!], jump.width, 0.1).material = this.roadMaterial;
    }
    this.roadMaterial.diffuseTexture = surfaceTexture(this.scene, 'asphalt');
    const rubber = mat('rubbered-racing-surface', '#161b20'); rubber.disableLighting = true; rubber.emissiveColor = Color3.FromHexString('#161b20'); rubber.diffuseTexture = surfaceTexture(this.scene, 'rubber'); rubber.useAlphaFromDiffuseTexture = true; rubber.alpha = raceSurfaceArt.wearOpacity;
    // Fade rubber into the straight and carry the broad, feathered wear band
    // towards each apex. Both edges stay on the authoritative road ribbon.
    const roadSides = roadEdges(p, track.roadWidth);
    const wearPaths: Vector3[][] = [[],[]];
    const deposits:number[]=[];
    for (let i=0;i<=n;i++) {
      const prev=p[(i+n-3)%n], mid=p[i], next=p[(i+3)%n];
      const ax=mid.x-prev.x, az=mid.z-prev.z, bx=next.x-mid.x, bz=next.z-mid.z;
      const bend=Math.tanh(1.5*Math.atan2(ax*bz-az*bx,ax*bx+az*bz));
      deposits.push(.20+.76*Math.min(1,Math.abs(bend)*2.8));
      const a=roadSides[0][i], b=roadSides[1][i];
      for (const side of [0,1]) {
        const f=.5 + bend*raceSurfaceArt.apexWear + (side-.5)*(.48+.14*Math.abs(bend));
        wearPaths[side].push(new Vector3(a.x+(b.x-a.x)*f,.121,a.z+(b.z-a.z)*f));
      }
    }
    const wear = MeshBuilder.CreateRibbon('established-tire-wear',{pathArray:wearPaths,uvs:wearPaths.flatMap((_,side)=>track.distances.map(d=>new Vector2(d/19,side)))},this.scene);
    wear.setVerticesData(VertexBuffer.ColorKind,wearPaths.flatMap(()=>deposits.flatMap(alpha=>[1,1,1,alpha])));
    wear.hasVertexAlpha=true;
    wear.material=rubber;
    const curbInner = roadEdges(p, track.roadWidth + .05), curbOuter = roadEdges(p, track.roadWidth + 1.45);
    for (let i = 0; i < n; i += 3) {
      const a = p[i], b = p[Math.min(i + 3, n)];
      for (const side of [0, 1]) {
        if (i < 35 || i > n - 12 || bridgeAt(a, track) || bridgeAt(b, track)) continue;
        // Follow the shared bounded road edge instead of overlapping straight boxes on bends.
        const inner = curbInner[side].slice(i, Math.min(i + 3, n) + 1);
        const pathArray = raceSurfaceArt.curbProfile.map(([f,y])=>inner.map((a,k)=>{
          const b=curbOuter[side][i+k];return new Vector3(a.x+(b.x-a.x)*f,y,a.z+(b.z-a.z)*f);
        }));
        const curb = MeshBuilder.CreateRibbon('curb', { pathArray, sideOrientation: Mesh.DOUBLESIDE }, this.scene);
        const colors:number[]=[];
        for(let j=0;j<curb.getTotalVertices();j++){
          const row=Math.floor(j/inner.length)%pathArray.length;
          const shade=raceSurfaceArt.curbProfile[row][2] * (j%inner.length===0?.86:1);
          colors.push(shade,shade,shade,1);
        }
        curb.setVerticesData(VertexBuffer.ColorKind,colors);
        // Each side's rows are wound oppositely. Orient the bevels towards daylight.
        const normals=curb.getVerticesData(VertexBuffer.NormalKind)!;
        for(let j=0;j<normals.length;j+=3)if(normals[j+1]<0){normals[j]*=-1;normals[j+1]*=-1;normals[j+2]*=-1;}
        curb.setVerticesData(VertexBuffer.NormalKind,normals);
        curb.material = Math.floor(i / 3) % 2 ? white : accent;
      }
    }
    }
    const black = mat('checker', '#303d40');
    const gate = startGate(track);
    const gateHeight=track.decks?(deckPlanningHeight(gate.center,track)??0):0;
    const startHeading = Math.atan2(gate.forward.x, gate.forward.z), startX = Math.sin(startHeading), startZ = Math.cos(startHeading);
    for (let row = 0; row < 2; row++) for (let col = 0; col < 10; col++) {
      const tile = MeshBuilder.CreateBox('start-checker', { width: 0.85, depth: gate.width / 10, height: 0.02 }, this.scene);
      const side = (col - 4.5) * gate.width / 10;
      tile.position.set(gate.center.x + startX * row * 0.85 + startZ * side, gateHeight+0.145, gate.center.z + startZ * row * 0.85 - startX * side); tile.rotation.y = startHeading - Math.PI / 2; tile.material = (row + col) % 2 ? white : black;
    }
    const startMat = mat('start-glow', theme.players[0]); startMat.emissiveColor = Color3.FromHexString(theme.players[0]).scale(0.5);
    this.marker = MeshBuilder.CreateGround('start-finish-gate', { width: gate.width, height: 1.6 }, this.scene); this.marker.position.set(gate.center.x, gateHeight+0.24, gate.center.z); this.marker.rotation.y = startHeading; this.marker.material = startMat; startMat.alpha = 0.32;
    // The drawing start box: tinted fill, solid border and two large arrows on the main straight.
    const zone = startZoneTriangles(track), guideColor = track.surface==='packed-snow'?theme.scene.structure:'#ffffff';
    const zoneMesh = (name: string, triangles: Triangle[], color: string, alpha: number) => {
      const positions = triangles.flatMap(t => t.flatMap(p => [p.x, gateHeight+0.27, p.z])), data = new VertexData();
      data.positions = positions; data.indices = Array.from({ length: positions.length / 3 }, (_, i) => i); data.normals = triangles.flatMap(() => [0,1,0,0,1,0,0,1,0]);
      const mesh = new Mesh(name, this.scene); data.applyToMesh(mesh);
      const material = mat(name, color); material.emissiveColor = Color3.FromHexString(color); material.disableLighting = true; material.backFaceCulling = false; material.alpha = alpha;
      mesh.material = material; mesh.isPickable = false; return mesh;
    };
    this.startFill = zoneMesh('drawing-start-fill', zone.fill, theme.players[0], startZoneAppearance.fillAlpha);
    this.approach = zoneMesh('drawing-approach-zone', zone.guide, guideColor, startZoneAppearance.guideAlpha);
    const err = mat('error', '#ec765a'); err.emissiveColor = Color3.FromHexString('#ec765a');
    this.errorMarker = MeshBuilder.CreateTorus('route-error', { diameter: 4, thickness: 0.25, tessellation: 32 }, this.scene); this.errorMarker.material = err; this.errorMarker.isVisible = false;
    const caution = mat('ramp-caution', '#ffbf3c'); caution.emissiveColor = Color3.FromHexString('#ffbf3c');
    this.rampWarning = MeshBuilder.CreateTorus('ramp-warning', { diameter: 15, thickness: 1.6, tessellation: 40 }, this.scene); this.rampWarning.material = caution; this.rampWarning.setEnabled(false);
    const cue = mat('hop-cue', '#7fe3ff'); cue.emissiveColor = Color3.FromHexString('#7fe3ff'); cue.disableLighting = true;
    this.hopCue = MeshBuilder.CreateTorus('hop-cue', { diameter: 10, thickness: 1, tessellation: 36 }, this.scene); this.hopCue.material = cue; this.hopCue.isPickable = false; this.hopCue.setEnabled(false);
    // Bake static scenery by material: curbs and foliage should not each cost a draw call.
    const staticGroups = new Map<number, Mesh[]>();
    for (const m of [...this.scene.meshes]) {
      if (!(m instanceof Mesh) || m.metadata?.dynamicScenery || m.getClassName() === 'LinesMesh' || m === this.marker || m === this.approach || m === this.startFill || m === this.errorMarker || m === this.rampWarning || m === this.hopCue || !m.material) continue;
      const group = staticGroups.get(m.material.uniqueId) ?? []; group.push(m); staticGroups.set(m.material.uniqueId, group);
    }
    for (const group of staticGroups.values()) {
      const material = group[0].material as StandardMaterial;
      const vertexAlpha = group.some(mesh => mesh.hasVertexAlpha);
      if (group.some(mesh => mesh.isVerticesDataPresent(VertexBuffer.ColorKind))) {
        for (const mesh of group) if (!mesh.isVerticesDataPresent(VertexBuffer.ColorKind)) mesh.setVerticesData(VertexBuffer.ColorKind, new Array(mesh.getTotalVertices() * 4).fill(1));
      }
      const merged = group.length > 1 ? Mesh.MergeMeshes(group, true, true, undefined, false, false) : group[0];
      if (merged) {
        if (material === this.roadMaterial) merged.name = 'asphalt';
        merged.isPickable = false; merged.hasVertexAlpha = vertexAlpha; merged.receiveShadows = !material.disableLighting; merged.freezeWorldMatrix();
        if (this.sceneryRuntime.shadowCasterMaterials.has(material) || material === white || material === accent) this.castShadow(merged);
      }
    }
    // Moving scenery (e.g. Tahoe's lift chairs) casts every frame; the rest joins the static shadow cache.
    void this.sceneryRuntime.lateShadowCasters?.then(meshes => { for (const mesh of meshes) if (!mesh.isDisposed()) this.castShadow(mesh, !!mesh.metadata?.dynamicScenery); });
    this.lapGhost = new LapGhost(this.scene,this.track,(x,z)=>this.groundSurface?.height(x,z));
    if(scenery==='night-city'){
      const glow=new GlowLayer('night-architecture-glow',this.scene,{mainTextureFixedSize:nightAppearance.glowTextureSize,blurKernelSize:nightAppearance.glowKernel});
      glow.intensity=nightAppearance.glowIntensity;
      // Only the already-batched emissive architecture enters the small glow render target.
      for(const mesh of this.scene.meshes)if(mesh instanceof Mesh&&(mesh.material?.name.startsWith('la-neon-')||mesh.material?.name==='la-windows'))glow.addIncludedOnlyMesh(mesh);
    }
    this.jumpFeedback = new JumpFeedback(this.scene);
    this.vehicle = new VehicleView(this.scene, theme); this.vehicles.push(this.vehicle); this.vehicle.update({ ...track.start, heading: startHeading });
    this.registerVehicleShadows(this.vehicle); void this.vehicle.loadAsset(visualAssets.vehicle).then(() => this.registerVehicleShadows(this.vehicle));
    for (const [url, material] of [[visualAssets.roadTexture, this.roadMaterial]] as const) {
      // Asphalt artwork must never replace the packed-dirt venue's own material.
      if (url && !track.sections && !track.surface) material.diffuseTexture = new Texture(assetUrl(url), this.scene, false, true, Texture.TRILINEAR_SAMPLINGMODE, undefined, () => { material.diffuseTexture?.dispose(); material.diffuseTexture = null; });
    }
    this.post = new PostEffects(this.scene, this.camera);
    installVenueLight(this.scene, track.id, this.materials);
    this.applyGraphics();
    // Loaded only for development builds; the inspector and browser budgets read drawCalls.
    if (import.meta.env.DEV) void import('@babylonjs/core/Instrumentation/sceneInstrumentation').then(({ SceneInstrumentation }) => {
      if (this.scene.isDisposed) return;
      this.instrumentation = new SceneInstrumentation(this.scene);
    });
    this.setTheme(theme); this.resize(); this.ready = true;
    // Mobile layout / dynamic viewport units may settle after window.resize.
    // Follow the canvas itself so its drawing buffer never stays portrait-sized
    // while CSS stretches it into landscape (or after a toolbar height change).
    this.canvasResizeObserver = new ResizeObserver(entries => {
      if (this.ready && entries.some(entry => entry.contentRect.width > 0 && entry.contentRect.height > 0)) this.resize();
    });
    this.canvasResizeObserver.observe(canvas);
  }
  /** Development comparisons: draw every caster each frame (false) or use the static shadow cache (true). */
  setStaticShadows(on: boolean) { this.shadowCache?.setEnabled(on); }
  /** Static casters are drawn into the shadow map once (StaticShadowCache); dynamic ones (cars, moving scenery) every frame. */
  private castShadow(mesh: AbstractMesh, dynamic = false) {
    this.shadowCasters.add(mesh); if (dynamic) this.dynamicCasters.add(mesh);
    if (this.shadowCache) this.shadowCache.add(mesh, dynamic); else this.shadows?.addShadowCaster(mesh, false);
  }
  private createShadows() {
    const tier = graphicsTiers[this.graphicsLevel], shadows = new ShadowGenerator(tier.shadowMapSize, this.light);
    if (tier.shadowFilter === 'pcss') { shadows.useContactHardeningShadow = true; shadows.contactHardeningLightSizeUVRatio = sceneTuning.lighting.contactHardening; }
    else shadows.usePercentageCloserFiltering = true;
    shadows.filteringQuality = { low: ShadowGenerator.QUALITY_LOW, medium: ShadowGenerator.QUALITY_MEDIUM, high: ShadowGenerator.QUALITY_HIGH }[tier.shadowQuality];
    shadows.bias = 0.0004; shadows.normalBias = 0.08; shadows.setDarkness(sceneTuning.lighting.shadowDarkness);
    this.shadowCache?.dispose(); this.shadowCache = new StaticShadowCache(this.scene, shadows);
    for (const mesh of this.shadowCasters) if (!mesh.isDisposed()) this.shadowCache.add(mesh, this.dynamicCasters.has(mesh));
    return shadows;
  }
  /** Sky, surfaces and post-processing for the current tier. Shadows are rebuilt by setGraphicsLevel. */
  private applyGraphics() {
    const tier = graphicsTiers[this.graphicsLevel], venue = venueSkies[this.scenery];
    if (tier.skyLighting && !this.skyFailed) {
      this.sky ??= loadSky(this.scene, venue.file, this.light.direction, () => { this.skyFailed = true; this.applyGraphics(); });
      this.scene.environmentTexture = this.sky; this.scene.environmentIntensity = venue.intensity;
    } else { this.scene.environmentTexture = this.proceduralSky; this.scene.environmentIntensity = 0.85; }
    const sky = this.scene.environmentTexture === this.sky ? this.sky : null;
    applySurfaceFinishes(this.scene, this.materials, this.scenery, tier, sky, venue.waterReflection);
    applyCloudShadows(this.scene, this.scenery, tier);
    setVenueLightEnabled(this.scene, tier.surfaceDetail);
    const ip = this.scene.imageProcessingConfiguration;
    ip.colorCurvesEnabled = true;
    ip.vignetteEnabled = true; ip.vignetteWeight = colorGrade.vignette.weight; ip.vignetteStretch = colorGrade.vignette.stretch; ip.vignetteColor.set(colorGrade.vignette.color[0], colorGrade.vignette.color[1], colorGrade.vignette.color[2], 0);
    {
      const curves = new ColorCurves(); curves.globalSaturation = colorGrade.saturation;
      curves.highlightsHue = colorGrade.highlights.hue; curves.highlightsDensity = colorGrade.highlights.density; curves.highlightsSaturation = colorGrade.highlights.saturation;
      curves.shadowsHue = colorGrade.shadows.hue; curves.shadowsDensity = colorGrade.shadows.density; curves.shadowsSaturation = colorGrade.shadows.saturation;
      ip.colorCurves = curves;
    }
    this.post.apply(tier, sky);
    this.governor.reset();
  }
  private setGraphicsLevel(level: GraphicsLevel) {
    if (level === this.graphicsLevel) return;
    this.graphicsLevel = level;
    this.shadows.dispose(); this.shadows = this.createShadows();
    this.applyGraphics(); this.resize();
  }
  /** Player setting: 'auto' (detected, steps down when slow) or a fixed tier. Never touches the simulation. */
  setGraphics(choice: GraphicsChoice) {
    // A fixed tier cancels any step Auto had queued, so it cannot lower the fixed tier later.
    selectGraphicsChoice(choice); if (choice !== 'auto') this.governor.reset();
    this.graphicsChoice = choice;
    this.setGraphicsLevel(resolveGraphics(choice, rendererName(this.engine)));
  }
  private ribbon(name: string, points: Point[], width: number, y: number) {
    const sides = roadEdges(points, width).map(side => side.map(p => new Vector3(p.x,y,p.z)));
    let travelled = 0;
    const uv = points.map((point, i) => { if (i) travelled += distance(point, points[i - 1]); return travelled / 7; });
    const mesh = MeshBuilder.CreateRibbon(name, { pathArray: sides, sideOrientation: Mesh.FRONTSIDE, uvs: sides.flatMap((_, side) => uv.map(u => new Vector2(u, side))) }, this.scene);
    // The surface is flat, including overlapping inside offsets at the tight S bend.
    mesh.setVerticesData(VertexBuffer.NormalKind, Array.from({ length: mesh.getTotalVertices() * 3 }, (_, i) => i % 3 === 1 ? 1 : 0));
    return mesh;
  }
  private openRibbon(name: string, points: Point[], width: number, y: number) {
    const sides = roadEdges(points,width,false).map(side=>side.map(p=>new Vector3(p.x,y,p.z)));
    const mesh = MeshBuilder.CreateRibbon(name, { pathArray: sides, sideOrientation: Mesh.DOUBLESIDE }, this.scene); mesh.setVerticesData(VertexBuffer.NormalKind, Array.from({ length: mesh.getTotalVertices() * 3 }, (_, i) => i % 3 === 1 ? 1 : 0)); return mesh;
  }
  private applyCameraFit(position:Vector3,target:Vector3,distance:number){
    this.camera.minZ=Math.max(1,distance/100);this.camera.maxZ=Math.max(1000,distance+600);
    this.camera.position.copyFrom(position);this.camera.setTarget(target);
    this.scene.updateTransformMatrix(true);this.post?.resize();
  }
  resize() {
    const box = this.canvas.getBoundingClientRect(), ratio = renderPixelRatio(this.graphicsLevel, box.width, box.height, window.devicePixelRatio || 1);
    if (box.width > 0 && Math.abs(this.engine.getHardwareScalingLevel() - 1 / ratio) > 1e-4) this.engine.setHardwareScalingLevel(1 / ratio);
    this.engine.resize();
    this.lines.forEach(line => line.resize()); this.ignoredLines.forEach(line => line.resize()); this.errorLine?.resize();
    const interactive = ['drawing', 'preview', 'handoff', 'ready', 'racing', 'countdown', 'paused'].includes(this.layoutMode);
    // Draw scenery edge to edge. Fit the course into a CSS safe rectangle instead of
    // shrinking the rendered viewport into a letterboxed strip. Every interactive phase
    // uses the same rectangle, so drawing, preview and racing project identically.
    const rect = this.canvas.getBoundingClientRect();
    const space = interactive ? document.querySelector('#course-space')?.getBoundingClientRect() : undefined;
    const left = space ? space.left - rect.left : 0, rightInset = space ? rect.right - space.right : 0;
    const top = space ? space.top - rect.top : 0, bottom = space ? rect.bottom - space.bottom : 0;
    const w = rect.width, h = rect.height;
    this.camera.viewport = new Viewport(0, 0, 1, 1);
    const aspect = this.engine.getRenderWidth() / this.engine.getRenderHeight();
    const fitTerrain=!!this.track.terrain&&interactive,key=[w,h,left,rightInset,top,bottom,aspect].map(n=>n.toFixed(5)).join('/');
    const cached = interactive ? this.overviewFits.get(key) : undefined;
    if(cached){this.cameraFrame=cached.frame;if(!this.applyDrawingFocus(false)&&!this.applyRacePose())this.applyCameraFit(cached.position,cached.target,cached.distance);return;}
    const elevation = (this.scenery==='airport'?(w<h?laxFramingAppearance.portraitElevation:laxAppearance.cameraElevation):this.scenery==='naval'?(w<h?fleetCamera.portraitElevation:Math.min(w,h)<=500?fleetCamera.phoneElevation:fleetCamera.desktopElevation):Math.max(this.scenery==='yosemite'?yosemiteAppearance.cameraElevation:0,Math.min(w,h)<=500?sceneTuning.camera.compactElevationDegrees:sceneTuning.camera.elevationDegrees)) * Math.PI / 180;
    const tangent = Math.tan(this.camera.fov / 2);
    const paths = [this.track.centerline,...(this.track.jumps??[]).map(j=>j.branch),...(this.track.hopShortcuts??[]).map(j=>j.branch)];
    const fitted = paths.flatMap((path,i)=>roadEdges(path,this.track.roadWidth,i===0).flatMap(side=>side.map((p,n)=>new Vector3(p.x,this.track.decks?(deckPlanningHeight(p,this.track)??0):this.track.terrain?terrainElevation(p,this.track):this.track.sections?roadHeight(this.track,path[n].courseProgress??0):0,p.z))));
    const sightPoints=fitTerrain?[...fitted.filter((_,i)=>i%8===0).map(p=>({x:p.x,y:p.y,z:p.z})),...paths.flatMap(path=>path.filter((_,i)=>i%4===0))]:[];
    for(const p of drawingStartBounds(this.track).corners) fitted.push(new Vector3(p.x,this.track.decks?(deckPlanningHeight(p,this.track)??0):0,p.z));
    // Reserve the complete manual-hop height envelope, including a ramp launch.
    const hopEnvelope = RULES.hopLaunchSpeed ** 2 / (2 * flightGravity('hop')) + FLIGHT_RULES.carHeight + 0.3;
    for (const p of [...fitted]) fitted.push(new Vector3(p.x, p.y+hopEnvelope, p.z));
    for(const j of this.track.jumps??[]) for(const along of [8,25,45]) fitted.push(new Vector3(j.from.x+j.forward.x*along,hopEnvelope+j.lipHeight+(this.track.decks?(j.takeoffElevation??0):0),j.from.z+j.forward.z*along));
    for(const j of this.track.jumps??[])if(j.kind==='crest'){const v=j.launchBoost!+RULES.maxSpeed*j.launchSlope!,at=RULES.maxSpeed*v/FLIGHT_RULES.gravity;fitted.push(new Vector3(j.from.x+j.forward.x*at,j.takeoffElevation!+v*v/(2*FLIGHT_RULES.gravity)+FLIGHT_RULES.carHeight+.3,j.from.z+j.forward.z*at));}
    // Apron walls define the readable course perimeter. Fit their real bounds,
    // without reserving another Hop envelope above scenery or fitting runway ends.
    if(this.scenery==='airport')for(const b of this.track.barriers.filter(b=>b.id.startsWith('lax-apron-edge-')))for(const p of b.footprint)fitted.push(new Vector3(p.x,b.baseHeight??0,p.z),new Vector3(p.x,(b.baseHeight??0)+b.height,p.z));
    // Fleet silhouettes and visible freeboard are part of the playable composition, not distant scenery.
    if(this.track.decks){for(const d of this.track.decks.filter(d=>d.vessel))for(const p of d.footprint)fitted.push(new Vector3(p.x,d.elevation+.2,p.z),new Vector3(p.x,-1.6,p.z));for(const b of this.track.barriers.filter(b=>b.vesselSurfaceId))for(const p of b.footprint)fitted.push(new Vector3(p.x,(b.baseHeight??0)+b.height,p.z));}
    const courseCenter = new Vector3((Math.min(...fitted.map(p=>p.x))+Math.max(...fitted.map(p=>p.x)))/2,0,(Math.min(...fitted.map(p=>p.z))+Math.max(...fitted.map(p=>p.z)))/2);
    const cx = (left-rightInset)/w, cy=(bottom-top)/h;
    const clearance = Math.min(w,h) <= 500 ? sceneTuning.camera.phoneRunoffClearancePixels : sceneTuning.camera.clearancePixels;
    const rx=Math.max(0.2,(w-left-rightInset-2*clearance)/w),ry=Math.max(0.2,(h-top-bottom-2*clearance)/h);
    const candidate = (degrees:number,angle=elevation)=>{
      const yaw=degrees*Math.PI/180;
      const away=new Vector3(Math.sin(yaw)*Math.cos(angle),Math.sin(angle),-Math.cos(yaw)*Math.cos(angle));
      const right=new Vector3(Math.cos(yaw),0,Math.sin(yaw)),up=Vector3.Cross(away,right);
      let d=0;
      for(const p of fitted){ const point=p.subtract(courseCenter),depth=Vector3.Dot(point,away); d=Math.max(d,depth+Math.max(Math.abs(Vector3.Dot(point,right)+cx*tangent*aspect*depth)/(tangent*aspect*rx),Math.abs(Vector3.Dot(point,up)+cy*tangent*depth)/(tangent*ry))); }
      const eye=away.scale(d).add(right.scale(-cx*tangent*aspect*d)).add(up.scale(-cy*tangent*d)).add(courseCenter);
      return {away,right,up,d,eye,hidden:hiddenTerrainRoadPoints(this.track,eye,sightPoints)};
    };
    let fit=candidate(this.scenery==='naval'?(w<h?fleetCamera.portraitAzimuth:Math.min(w,h)<=500?fleetCamera.phoneAzimuth:fleetCamera.desktopAzimuth):sceneTuning.camera.azimuthDegrees);
    const initialChoices=[fit],yawRange=fitTerrain&&this.scenery!=='yosemite'?360:180;
    if(this.scenery!=='naval')for(let yaw=0;yaw<yawRange;yaw+=sceneTuning.camera.azimuthStep){const c=candidate(yaw);initialChoices.push(c);if(c.hidden<fit.hidden||(c.hidden===fit.hidden&&c.d<fit.d*0.995))fit=c;}
    if(fitTerrain){
      // Raise the fixed angle only when the steep terrain needs it. Validate
      // through the same intersection that drawing will use, before input starts.
      let blocked=terrainDrawingOcclusion(this.track,fit.eye,sightPoints);
      initialChoices.sort((a,b)=>a.hidden-b.hidden||a.d-b.d);
      for(const c of initialChoices.slice(0,8)){
        if(blocked===0)break;const count=terrainDrawingOcclusion(this.track,c.eye,sightPoints);
        if(count<blocked){fit=c;blocked=count;}
      }
      for(const degrees of sceneTuning.camera.terrainElevationDegrees){
        const angle=degrees*Math.PI/180;if(angle<elevation||blocked===0)continue;
        const choices=[];
        for(let yaw=0;yaw<yawRange;yaw+=sceneTuning.camera.azimuthStep)choices.push(candidate(yaw,angle));
        choices.sort((a,b)=>a.hidden-b.hidden||a.d-b.d);
        for(const c of choices.slice(0,3)){
          const count=terrainDrawingOcclusion(this.track,c.eye,sightPoints);
          if(count<blocked){fit=c;blocked=count;}if(blocked===0)break;
        }
      }
    }
    const {away,right,up,d:cameraDistance}=fit;
    const offset=right.scale(-cx*tangent*aspect*cameraDistance).add(up.scale(-cy*tangent*cameraDistance)).add(courseCenter);
    // Narrow portrait fits may place the camera beyond the old 1000 m far plane.
    // Keep the whole venue visible and retain depth precision at the road surface.
    const position=away.scale(cameraDistance).add(offset);
    this.cameraFrame={away,right,up,cx,cy,rx,ry,tangent,aspect,distance:cameraDistance,center:courseCenter,height:(p:Point)=>this.track.decks?(deckPlanningHeight(p,this.track)??0):this.track.terrain?terrainElevation(p,this.track):planningHeight(p,this.track)};
    if (interactive) {
      if (this.overviewFits.size >= 8) this.overviewFits.delete(this.overviewFits.keys().next().value!);
      this.overviewFits.set(key, { position, target: offset, distance: cameraDistance, frame: this.cameraFrame });
    }
    // Input/projection can run before the next rendered frame after a mode change.
    if(!this.applyDrawingFocus(false)&&!this.applyRacePose())this.applyCameraFit(position,offset,cameraDistance);
  }
  /**
   * Phone sector drawing: the overview's own orientation, `zoom` times closer, positioned to show
   * as much of the upcoming `course` (ordered points from the end of the line onwards) as fits,
   * with every `anchor` (the line's end, or the start box) comfortably inside. null returns to
   * the overview. A continuation touch can catch and hold an animated glide.
   */
  setDrawingFocus(focus:{course:Point[];anchors?:Point[];zoom:number}|null,animate=true){
    const previousFocus = this.drawingFocus;
    this.drawingFocus=focus?{course:focus.course,anchors:focus.anchors??[],zoom:focus.zoom}:null;
    if (this.layoutMode !== 'drawing') return; // The upcoming drawing layout will fit the new viewport.
    if(!focus){this.cameraTween=undefined;if(previousFocus)this.resize();return;}
    if(!this.applyDrawingFocus(animate))this.resize();
  }
  private applyDrawingFocus(animate:boolean){
    const f=this.cameraFrame,focus=this.drawingFocus;
    if(!f||!focus||this.layoutMode!=='drawing'||!focus.course.length)return false;
    const d=f.distance/Math.max(1,focus.zoom),lift=(p:Point)=>new Vector3(p.x,f.height(p),p.z);
    // Inside the safe rectangle (shrunk by `margin`) of a camera at distance d aimed via centre c.
    const inside=(p:Vector3,c:Vector3,margin:number)=>{const q=p.subtract(c),depth=Vector3.Dot(q,f.away);return d>=depth+Math.max(Math.abs(Vector3.Dot(q,f.right)+f.cx*f.tangent*f.aspect*depth)/(f.tangent*f.aspect*f.rx*margin),Math.abs(Vector3.Dot(q,f.up)+f.cy*f.tangent*depth)/(f.tangent*f.ry*margin));};
    const course=focus.course.map(lift),anchors=focus.anchors.map(lift);
    let best=course[0],run=-1;
    for(const c0 of course){
      const c=new Vector3(c0.x,0,c0.z);
      if(!anchors.every(a=>inside(a,c,sectorDrawingAppearance.anchorMargin)))continue;
      let n=0;while(n<course.length&&inside(course[n],c,sectorDrawingAppearance.courseMargin))n++;
      if(n>run){run=n;best=c;}
    }
    const center=new Vector3(best.x,0,best.z);
    const target=f.right.scale(-f.cx*f.tangent*f.aspect*d).add(f.up.scale(-f.cy*f.tangent*d)).add(center),position=f.away.scale(d).add(target);
    if(animate&&!this.reducedMotion.matches && Vector3.DistanceSquared(position, this.camera.position) > .01){
      this.cameraTween={fromPos:this.camera.position.clone(),fromTarget:this.camera.getTarget().clone(),toPos:position,toTarget:target,distance:d,start:performance.now(),duration:sectorDrawingAppearance.glideMs};this.cameraGlides++;
    }else{this.cameraTween=undefined;this.applyCameraFit(position,target,d);}
    return true;
  }
  /** The glowing end of a partial phone drawing: touch it to continue. null hides it. */
  showContinueHandle(point:Point|null,colour?:string){
    if(!point){if(this.continueHandle)this.continueHandle.isVisible=false;return;}
    if(!this.continueHandle){
      const m=new StandardMaterial('continue-handle',this.scene);m.disableLighting=true;m.alpha=.85;m.backFaceCulling=false;m.metadata={roadsterOverlay:true};
      const h=MeshBuilder.CreateTorus('continue-handle',{diameter:sectorDrawingAppearance.handleDiameter,thickness:sectorDrawingAppearance.handleThickness,tessellation:32},this.scene);h.material=m;h.isPickable=false;h.metadata={dynamicScenery:true};this.continueHandle=h;
    }
    const h=this.continueHandle,m=h.material as StandardMaterial,c=Color3.FromHexString(colour??sectorDrawingAppearance.handle);m.emissiveColor=c;m.diffuseColor=c;
    h.position.set(point.x,(this.cameraFrame?.height(point)??0)+.35,point.z);h.isVisible=true;
  }
  setLayout(mode: string) {
    if (mode !== 'drawing') { this.drawingFocus = null; this.cameraTween = undefined; }
    if (mode !== 'racing') this.racePose = undefined;
    this.layoutMode = mode;
    const menu=['welcome','setup','results'].includes(mode);
    this.scene.imageProcessingConfiguration.exposure = this.scenery==='night-city' ? (menu?nightAppearance.menuExposure:nightAppearance.gameExposure) : (menu ? 0.45 : 1.12);
    this.resize();
  }
  setTheme(theme: PresentationTheme) {
    theme = sceneryTheme(theme, this.scenery);
    this.theme = theme;
    // Scenery fills the entire viewport; UI surfaces are small independent overlays.
    this.scene.clearColor = Color4.FromHexString(`${theme.ui.surface}ff`);
    for (const [role, color] of Object.entries({ 'barrier-concrete': theme.venue.concrete, 'galvanized-rail': theme.venue.metal, 'race-red': theme.venue.accent, 'race-charcoal': theme.venue.rubber, 'track-ivory': theme.venue.marking, 'asphalt-repair': theme.venue.repair })) {const material=this.materials.get(role);if(material)material.diffuseColor=Color3.FromHexString(color);}
    for (const role of ['water', 'shallows', 'foam', 'terrain', 'embankment', 'asphalt', 'shoulder', 'curb', 'foliage', 'foliageLight', 'rock', 'trunk'] as const) { const m = this.materials.get(role); if (m && !m.metadata?.absoluteVertexColors) { m.diffuseColor = Color3.FromHexString(theme.scene[role]); if (m.disableLighting) m.emissiveColor = m.diffuseColor.clone(); } }
    for (const [role, color] of [['wet-sand', theme.scene.shoulder], ['water-glints', theme.scene.foam], ['architecture', theme.scene.curb], ['architecture-trim', theme.scene.structure], ['architecture-glass', theme.scene.glass], ['architecture-accent', this.scenery === 'coastal' ? theme.players[0] : theme.venue.accent], ['orbital-metal', theme.venue.metal]]) { const m = this.materials.get(role); if (!m) continue; m.diffuseColor = Color3.FromHexString(color); if (m.disableLighting) m.emissiveColor = m.diffuseColor.clone(); }
    this.terrainMaterial.emissiveColor = Color3.FromHexString(theme.scene.terrain).scale(0.015);
    this.materials.get('accent')!.diffuseColor = Color3.FromHexString('#b32a35');
    this.materials.get('start-glow')!.diffuseColor = Color3.FromHexString(theme.players[0]);
    this.light.intensity = sceneTuning.lighting.sunlight * theme.scene.sunlight; this.vehicles.forEach(vehicle => vehicle.setTheme(theme));
    this.setPlanningPlayer(this.activePlayer);
  }
  /** Render scale (device pixels per CSS pixel), recent frame times and Auto step-downs: what Settings shows. */
  /**
   * Starts sampling a fresh race (a new local race, Restart, or a new online round) drawn in app `phase`. `lateStart`
   * marks a race joined in progress. The first interval starts at the next drawn frame, never before the race.
   */
  beginRaceSample(lateStart = false, phase?: string) {
    if (phase !== undefined) this.sampleKind = frameKindFor(phase);
    const canvas = this.engine.getRenderingCanvas();
    this.raceSample = new RaceSampler(this.graphicsLevel, automaticTierChanges(), lateStart, `${canvas?.clientWidth ?? 0}x${canvas?.clientHeight ?? 0}`);
  }
  /** The app phase now being drawn (racing, countdown, coaching, paused…): intervals are charged to the phase that began them. */
  setSamplePhase(phase: string) { this.sampleKind = frameKindFor(phase); }
  /** A render callback the app skipped because a full-screen panel covers the scene: counted, nothing drawn. */
  renderSkipped(time: number) { this.lastFrame = 0; this.raceSample?.covered(time * 1000); }
  /** Racing time the running race's sampler has recorded so far (ms); undefined with no race sample (U0.10.1 F1). */
  raceSampleRacingMs(): number | undefined { return this.raceSample?.racingElapsedMs; }
  /** Ends the race's sample: frame times, long gaps, tier and render size, read before the scene can be replaced. */
  endRaceSample(): RaceFrameSample | undefined {
    const r = this.raceSample; this.raceSample = undefined;
    if (!r) return undefined;
    const canvas = this.engine.getRenderingCanvas(), changes = automaticTierChanges();
    return r.summary({ sessionStartLevel: automaticStartLevel(), level: this.graphicsLevel, changesDuring: changes.slice(r.changesBefore.length),
      stepDownPending: this.graphicsChoice === 'auto' && automaticStepDownPending(), scale: 1 / this.engine.getHardwareScalingLevel(),
      renderWidth: this.engine.getRenderWidth(), renderHeight: this.engine.getRenderHeight(), cssWidth: canvas?.clientWidth ?? 0, cssHeight: canvas?.clientHeight ?? 0,
      devicePixelRatio: typeof devicePixelRatio === 'number' ? devicePixelRatio : 1 });
  }
  renderStats() {
    const sorted = [...this.recentFrames].sort((a, b) => a - b), at = (q: number) => sorted.length ? sorted[Math.min(sorted.length - 1, Math.floor(sorted.length * q))] : null;
    return { scale: 1 / this.engine.getHardwareScalingLevel(), frameP50Ms: at(0.5), frameP95Ms: at(0.95), stepDowns: this.stepDowns };
  }
  setPlayers(count: number) {
    while (this.vehicles.length < count) {
      const vehicle = new VehicleView(this.scene, this.theme); this.vehicles.push(vehicle);
      this.registerVehicleShadows(vehicle); void vehicle.loadAsset(visualAssets.vehicle).then(() => this.registerVehicleShadows(vehicle));
    }
    this.vehicles.forEach((vehicle, player) => { vehicle.setEnabled(player < count); vehicle.setIdentity(count > 1 ? player : null, this.theme); });
  }
  setDriverPaints(colors: string[]) { this.driverColors = colors; this.vehicles.forEach((vehicle, index) => vehicle.setPaint(colors[index])); this.setPlanningPlayer(this.activePlayer); }
  private registerVehicleShadows(vehicle: VehicleView) {
    if (this.scene.isDisposed) return;
    for (const mesh of vehicle.root.getChildMeshes()) if (mesh.material && !mesh.material.needAlphaBlending()) {
      if(mesh.metadata?.shadowOnly){this.castShadow(mesh,true);continue;}
      // Instanced car parts (B09) are lit through their template, so the fill light must include it too.
      for(const lit of [mesh,(mesh as InstancedMesh).sourceMesh].filter(Boolean))if(this.vehicleFill&&!this.vehicleFill.includedOnlyMeshes.includes(lit))this.vehicleFill.includedOnlyMeshes.push(lit);
      mesh.receiveShadows = true;
      // The closed hull includes cabin/tyres; retain the detailed raised wing separately.
      if (mesh.name === 'roadster-metal') this.castShadow(mesh, true);
    }
    if(this.vehicleFill?.includedOnlyMeshes.length)this.vehicleFill.setEnabled(true);
  }
  showVehicles(player: number | null, count: number) { this.vehicles.forEach((vehicle, i) => vehicle.setEnabled(i < count && (player === null || i === player))); }
  setPlanningPlayer(player: number | null) {
    this.activePlayer = player;
    // A stale index past a shortened paint list falls back to the theme identity (review 2026-11-30 B07, finding 3).
    const index = player ?? 0, color = Color3.FromHexString(this.driverColors?.[index] ?? this.theme.players[index % this.theme.players.length]);
    this.materials.get('start-glow')!.diffuseColor = color;
    this.materials.get('start-glow')!.emissiveColor = color.scale(0.5);
  }
  get visibleRouteCount() { return this.lines.length; }
  groundPoint(clientX: number, clientY: number, previous?:Point): Point | null {
    const rect = this.canvas.getBoundingClientRect();
    // Babylon applies hardware scaling internally. Compensate for drawing-buffer
    // integer rounding first (e.g. 667 CSS px at 1.5x becomes 1000 device px).
    const scale = this.engine.getHardwareScalingLevel();
    const x = (clientX - rect.left) * this.engine.getRenderWidth() / rect.width * scale;
    const y = (clientY - rect.top) * this.engine.getRenderHeight() / rect.height * scale;
    const ray = this.scene.createPickingRay(x, y, Matrix.Identity(), this.camera);
    if(this.track.sections||this.track.terrain)return drawingRay(ray,this.track,previous);
    if (Math.abs(ray.direction.y) < 1e-8) return null;
    let t = (0.15 - ray.origin.y) / ray.direction.y;
    const flat = { x: ray.origin.x + ray.direction.x * t, z: ray.origin.z + ray.direction.z * t };
    // Intersect the authored ramp plane analytically, using the same height as simulation.
    for (const j of this.track.jumps ?? []) for (const [start, end, base, slope] of [[0, j.rampLength, 0, j.lipHeight / j.rampLength], [j.rampLength, j.rampLength + j.gap, j.lipHeight, -j.lipHeight / j.gap]]) {
      const numerator = 0.15 + base + slope * ((ray.origin.x - j.from.x) * j.forward.x + (ray.origin.z - j.from.z) * j.forward.z - start) - ray.origin.y;
      const denominator = ray.direction.y - slope * (ray.direction.x * j.forward.x + ray.direction.z * j.forward.z);
      const hit = numerator / denominator, p = { x: ray.origin.x + ray.direction.x * hit, z: ray.origin.z + ray.direction.z * hit };
      const c = jumpCoordinates(p, j);
      if (hit > 0 && c.along >= start && c.along <= end && Math.abs(c.across) <= j.width / 2) return p;
    }
    return flat;
  }
  project(point: Point & { y?: number }) {
    const rect = this.canvas.getBoundingClientRect();
    const viewport = this.camera.viewport.toGlobal(this.engine.getRenderWidth(), this.engine.getRenderHeight());
    // Camera viewports count Y from the bottom; screen projection counts from the top.
    viewport.y = this.engine.getRenderHeight() - viewport.y - viewport.height;
    const v = Vector3.Project(new Vector3(point.x, point.y ?? planningHeight(point, this.track) + 0.15, point.z), Matrix.Identity(), this.scene.getTransformMatrix(), viewport);
    return { x: rect.left + v.x / this.engine.getRenderWidth() * rect.width, y: rect.top + v.y / this.engine.getRenderHeight() * rect.height };
  }
  private updateLiveLine(lines: PaceLine[], index: number, points: Point[], speeds: number[], ignored: boolean) {
    let current = lines[index];
    if (!(current instanceof LivePaceLine) || current.capacity < points.length || current.appearance !== this.theme) {
      current?.dispose();
      const capacity = Math.max(64, 2 ** Math.ceil(Math.log2(points.length)));
      current = lines[index] = new LivePaceLine(this.scene, capacity, this.theme, ignored);
    }
    (current as LivePaceLine).update(points, speeds, this.track);
  }
  drawLine(samples: DrawSample[] | CompiledRoute | null, drawing?: DrawingTrim) {
    if (Array.isArray(samples)) {
      const start = drawingStart(samples, this.track);
      let mutedCount = 0;
      const muted = (points: Point[]) => {
        if (points.length > 1) this.updateLiveLine(this.ignoredLines, mutedCount++, points, [], true);
      };
      let counted: DrawSample[] = [];
      if (start) {
        const trimmed = trimDrawing(samples, this.track);
        muted(start.leadIn);
        if (trimmed.ok) muted(trimmed.tail);
        counted = prepareDrawingSamples(trimmed.ok ? trimmed.samples : [start.sample, ...samples.slice(start.next)]);
      } else muted(samples);
      this.ignoredLines.splice(mutedCount).forEach(line => line.dispose());
      if (counted.length > 1) this.updateLiveLine(this.lines, 0, counted, gestureSpeeds(counted, this.track.length), false);
      this.lines.splice(counted.length > 1 ? 1 : 0).forEach(line => line.dispose());
      return;
    }
    this.lines.forEach(line => line.dispose()); this.lines = [];
    this.ignoredLines.forEach(line => line.dispose()); this.ignoredLines = [];
    if (!samples) return;
    const points = samples.points;
    const muted = (stroke: DrawSample[]) => { if (stroke.length > 1) this.ignoredLines.push(new PaceLine(this.scene, stroke, stroke.map(() => 9), this.theme, 0, false, false, true, this.track)); };
    if (drawing) { muted(drawing.leadIn); muted(drawing.tail); }
    if (points.length > 1) this.lines.push(new PaceLine(this.scene, points, points.map(p => p.desiredSpeed), this.theme, 0, false, false, false, this.track));
  }
  drawRaceLines(routes: CompiledRoute[]) {
    this.drawLine(null);
    routes.forEach((route, player) => {
      this.lines.push(new PaceLine(this.scene, route.points, route.points.map(p => p.desiredSpeed), this.theme, player, true, false, false, this.track));
    });
  }
  showRampWarnings(points: Point[]) {
    this.rampWarningRings.forEach(ring => ring.dispose()); this.rampWarningRings = [];
    const place = (mesh: Mesh | InstancedMesh, point: Point) => mesh.position.set(point.x, (this.track.decks ? planningHeight(point, this.track) : 0) + 0.8, point.z);
    this.rampWarning.setEnabled(points.length > 0);
    points.forEach((point, i) => {
      if (!i) { place(this.rampWarning, point); return; }
      const ring = this.rampWarning.createInstance('ramp-warning-' + i); place(ring, point); this.rampWarningRings.push(ring);
    });
  }
  /** Shows the Hop cue at a lip (race only, your own shortcut), or hides it. */
  showHopCue(point: Point | null) {
    this.hopCue.setEnabled(!!point);
    if (point) this.hopCue.position.set(point.x, (this.track.decks ? planningHeight(point, this.track) : 0) + 0.6, point.z);
  }
  /** Clears the preview markers; with a point, marks the first crash stretch. Ramp rings are cleared only by a bare call. */
  showError(point?: Point, section?: Point[]) { if (!point) this.showRampWarnings([]); this.errorLine?.dispose(); this.errorLine = undefined; this.errorMarker.isVisible = !!point; if (point) this.errorMarker.position.set(point.x, (this.track.decks?planningHeight(point,this.track):0)+0.3, point.z); if (section) this.errorLine = new PaceLine(this.scene, section, section.map(() => 9), this.theme, 0, false, true, false, this.track); }
  showStart(show: boolean) { this.marker.isVisible = show; this.approach.isVisible = show; this.startFill.isVisible = show; }
  get depthFeatures() { return { refinements: this.sceneryRuntime.refinements ?? [], hopCores: this.scene.meshes.filter(m=>m.name === 'four-downward-cold-gas-cores' && m.isEnabled() && m.isVisible).length, vehicleScale: sceneTuning.vehicle.racingScale, ghostVisible:this.lapGhost.visible, graphicsLevel: this.graphicsLevel, graphicsChoice: this.graphicsChoice, renderer: this.engine.isWebGPU ? 'webgpu' : 'webgl2', postPasses: this.post.passes, sky: this.scene.environmentTexture?.name ?? null, decorativeMotion: this.scene.meshes.filter(m => m.metadata?.dynamicScenery).map(m => ({name: m.name, rotation: m.rotation.asArray(), position: m.position.asArray()})), perspective: this.camera.mode === Camera.PERSPECTIVE_CAMERA, shadowMapSize: this.shadows.getShadowMap()?.getSize().width ?? 0, shadowCasters: [...this.shadowCasters].filter(m => !m.isDisposed()).length, staticShadows: { enabled: this.shadowCache?.enabled ?? false, ...this.shadowCache?.stats, perFrameCasters: this.shadows.getShadowMap()?.renderList?.length ?? 0 }, renderReady: this.scene.isReady(), worldReady: this.scene.isReady(), pending: this.scene.meshes.filter(m => !m.isReady(true)).map(m => m.name), carTriangles: this.vehicle.triangleCount, pace: this.theme.pace, lineWidths: this.lines.map(line => line.cssWidths), ignoredStrokeCount: this.ignoredLines.length }; }
  render(time: number, covered = false) {
    // The first frame starts deferred scenery loading. Once Home covers the canvas,
    // the DOM artwork and menus can run without redrawing the hidden track or its shadows.
    if (covered && this.renderedOnce) { this.renderSkipped(time); return; }
    const reduced = this.reducedMotion.matches, frameMs = this.lastFrame ? (time - this.lastFrame) * 1000 : 0; this.lastFrame = time;
    // The Hop cue pulses in size (steady with reduced motion).
    if (this.hopCue.isEnabled()) this.hopCue.scaling.setAll(reduced ? 1 : 1 + 0.12 * Math.sin(time * Math.PI * 2 * 1.2));
    // The start box border and arrows breathe gently while visible, so a first-time player finds them.
    if (this.approach.isVisible && this.approach.material) { const z = startZoneAppearance; this.approach.material.alpha = reduced ? z.guideAlpha : z.pulseLow + (z.guideAlpha - z.pulseLow) * (0.5 + 0.5 * Math.cos(time * Math.PI * 2 * z.pulseHz)); }
    if (frameMs > 0 && frameMs <= 250) { this.recentFrames.push(frameMs); if (this.recentFrames.length > 600) this.recentFrames.shift(); }
    if (this.raceSample) {
      const canvas = this.engine.getRenderingCanvas();
      this.raceSample.viewport(`${canvas?.clientWidth ?? 0}x${canvas?.clientHeight ?? 0}`);
      this.raceSample.frame(time * 1000, this.sampleKind, { hidden: this.interrupted, loading: this.scene.getWaitingItemsCount() > 0 });
    }
    this.interrupted = false;
    if (this.graphicsChoice === 'auto' && this.governor.sample(frameMs)) requestAutomaticStepDown();
    // Rebuilding shadows and passes can stall a frame; never do it mid-race (it would trigger the slow-frame pause).
    if (!['racing', 'countdown'].includes(this.layoutMode)) {
      const next = applyAutomaticStepDown(this.graphicsChoice, this.layoutMode);
      if (next && next !== this.graphicsLevel) { this.stepDowns++; this.setGraphicsLevel(next); this.raceSample?.markLoading(); this.onGraphicsChange?.(next); }
    }
    SurfaceDetailPlugin.time = reduced ? 0 : time;
    if(this.cameraTween){
      const t=this.cameraTween,u=Math.min(1,(performance.now()-t.start)/t.duration),e=u*u*(3-2*u);
      this.applyCameraFit(Vector3.Lerp(t.fromPos,t.toPos,e),Vector3.Lerp(t.fromTarget,t.toTarget,e),t.distance);
      if(u>=1)this.cameraTween=undefined;
    }
    if(this.continueHandle?.isVisible){const k=reduced?1:1+Math.sin(time*5)*.12;this.continueHandle.scaling.set(k,1,k);}
    this.post.update();
    (this.marker.material as StandardMaterial).alpha = reduced ? 0.32 : 0.29 + Math.sin(time * 3) * 0.05;
    this.sceneryRuntime.update(time, reduced);
    this.jumpFeedback.update(time, reduced);
    // Each instrumented scene restarts the shared engine counter as it begins rendering.
    this.scene.render();
    this.renderedOnce = true;
    this.drawCalls = this.instrumentation?.drawCallsCounter.current ?? 0;
  }
  dispose(disposeEngine = true) { this.ready = false; this.canvasResizeObserver.disconnect(); document.removeEventListener('visibilitychange', this.markInterrupted); window.removeEventListener('pageshow', this.markInterrupted); this.post.dispose(); this.instrumentation?.dispose(); this.scene.dispose(); if (disposeEngine) this.engine.dispose(); }
}
