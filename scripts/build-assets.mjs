// Builds the optimised 3D assets shipped with the game.
//   node scripts/build-assets.mjs <quaterniusDir>
// <quaterniusDir> holds Quaternius packs (CC0 1.0, https://quaternius.com):
//   universal-animation-library/Unreal-Godot/UAL1.glb   rigged mannequin + 120 clips
//   stylized-nature-megakit/glTF/*.gltf                 trees, rocks, plants
// Output (public/models):
//   climber.glb – mannequin with only the clips the game uses, resampled + meshopt
//   nature.glb  – every prop as a named root node, textures deduped + WebP 512px
import path from 'node:path';
import fs from 'node:fs';
import sharp from 'sharp';
import { MeshoptEncoder, MeshoptSimplifier } from 'meshoptimizer';
import { NodeIO } from '@gltf-transform/core';
import { ALL_EXTENSIONS, EXTMeshoptCompression } from '@gltf-transform/extensions';
import { dedup, prune, resample, meshopt, textureCompress, mergeDocuments, weld, unpartition, simplify } from '@gltf-transform/functions';

const root = process.argv[2];
if (!root) throw new Error('usage: build-assets.mjs <quaterniusDir>');
await MeshoptEncoder.ready;
await MeshoptSimplifier.ready;
const io = new NodeIO().registerExtensions(ALL_EXTENSIONS).registerDependencies({ 'meshopt.encoder': MeshoptEncoder });
const out = 'public/models';
fs.mkdirSync(out, { recursive: true });
const kb = (f) => `${(fs.statSync(f).size / 1024).toFixed(0)} KB`;

// ---------------------------------------------------------------- climber
const CLIPS = [
  'Idle_Loop', 'Idle_LookAround_Loop', 'Idle_Tired_Loop', 'Climb_Up_Loop', 'Climb_Idle_Loop', 'ClimbLedge',
  'Celebration', 'Dance_Loop', 'Hit_Head', 'Hit_Chest', 'Crying', 'Death01', 'Jump_Start', 'Jump_Land', 'Walk_Loop', 'BackFlip',
];
{
  const doc = await io.read(path.join(root, 'universal-animation-library/Unreal-Godot/UAL1.glb'));
  for (const a of doc.getRoot().listAnimations()) {
    if (CLIPS.includes(a.getName())) continue;
    for (const c of a.listChannels()) c.dispose();
    for (const smp of a.listSamplers()) smp.dispose();
    a.dispose();
  }
  await doc.transform(prune(), resample({ tolerance: 1e-4 }), dedup(), meshopt({ encoder: MeshoptEncoder, level: 'medium' }));
  await io.write(path.join(out, 'climber.glb'), doc);
  console.log('climber.glb', kb(path.join(out, 'climber.glb')), doc.getRoot().listAnimations().map((a) => a.getName()).join(','));
}

// ---------------------------------------------------------------- nature
const PROPS = [
  'Pine_1', 'Pine_2', 'Pine_4', 'Pine_5', 'GiantPine_1', 'GiantPine_2',
  'CommonTree_1', 'CommonTree_2', 'Birch_1', 'Birch_2', 'TwistedTree_1', 'TwistedTree_2', 'DeadTree_1', 'DeadTree_2',
  'CherryBlossom_1', 'CherryBlossom_2', 'TallThick_1',
  'Bush_Common', 'Bush_Large', 'Bush_Common_Flowers', 'Bush_Large_Flowers', 'Bush_Long_1',
  'Rock_Big_1', 'Rock_Big_2', 'Rock_Medium_1', 'Rock_Medium_2', 'Rock_Medium_3', 'Rock_Medium_4',
  'Pebble_Round_1', 'Pebble_Round_2', 'Pebble_Round_3', 'Pebble_Square_1', 'Pebble_Square_2',
  'Fern_1', 'Fern_2', 'Plant_1_Big', 'Plant_7_Big', 'Plant_2', 'Flower_3_Group', 'Flower_4_Group', 'Flower_7_Group',
  'Grass_Common_Tall', 'Grass_Wispy_Tall', 'Grass_Wide_Tall', 'Mushroom_RedCap', 'Mushroom_Common', 'Mushroom_Laetiporus',
];
{
  const dir = path.join(root, 'stylized-nature-megakit/glTF');
  const doc = await io.read(path.join(dir, `${PROPS[0]}.gltf`));
  const scene = doc.getRoot().getDefaultScene() ?? doc.getRoot().listScenes()[0];
  const wrap = (sc, name) => {
    const holder = doc.createNode(name);
    for (const n of sc.listChildren()) { sc.removeChild(n); holder.addChild(n); }
    return holder;
  };
  scene.addChild(wrap(scene, PROPS[0]));
  for (const name of PROPS.slice(1)) {
    const src = await io.read(path.join(dir, `${name}.gltf`));
    const map = mergeDocuments(doc, src);
    for (const s of src.getRoot().listScenes()) {
      const merged = map.get(s);
      scene.addChild(wrap(merged, name));
      merged.dispose();
    }
  }
  await doc.transform(
    dedup(),
    prune({ keepLeaves: true }),
    weld(),
    simplify({ simplifier: MeshoptSimplifier, ratio: 0.55, error: 0.002, lockBorder: true }),
    unpartition(),
    textureCompress({ encoder: sharp, targetFormat: 'webp', resize: [256, 256], slots: /normalTexture/ }),
    textureCompress({ encoder: sharp, targetFormat: 'webp', resize: [512, 512], quality: 82 }),
    meshopt({ encoder: MeshoptEncoder, level: 'medium' }),
  );
  doc.createExtension(EXTMeshoptCompression).setRequired(true);
  await io.write(path.join(out, 'nature.glb'), doc);
  console.log('nature.glb', kb(path.join(out, 'nature.glb')), scene.listChildren().length, 'props');
}

// Desert / volcanic rock texture variants (applied at runtime).
for (const [src, dst] of [['Rocks_Desert_Diffuse.png', 'rocks_desert.webp'], ['Rocks_Diffuse.png', 'rocks.webp']]) {
  await sharp(path.join(root, 'stylized-nature-megakit/glTF', src)).resize(512, 512).webp({ quality: 82 }).toFile(path.join(out, dst));
}
fs.writeFileSync(path.join(out, 'LICENSE.txt'), 'All models in this folder are by Quaternius (https://quaternius.com), released under CC0 1.0 Universal (public domain).\nSource packs: Universal Animation Library, Stylized Nature MegaKit.\n');
