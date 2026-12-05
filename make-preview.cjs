const fs = require('node:fs');
const path = require('node:path');
const { createRequire } = require('node:module');
const requireTools = fs.existsSync(path.join(__dirname, 'node_modules', 'gifenc'))
  ? require
  : createRequire(path.resolve(__dirname, '../keyboard-pet-layers/tools/validation/package.json'));
const { PNG } = requireTools('pngjs');
const { GIFEncoder, quantize, applyPalette } = requireTools('gifenc');
const frames = fs.readdirSync(path.join(__dirname, 'previews/animation-frames')).filter(f => f.endsWith('.png')).sort().map(f => {
  const png = PNG.sync.read(fs.readFileSync(path.join(__dirname, 'previews/animation-frames', f)));
  for (let y = 0; y < png.height; y++) for (let x = 0; x < png.width; x++) {
    const p = (y * png.width + x) * 4, a = png.data[p + 3] / 255;
    const background = ((x / 16 | 0) + (y / 16 | 0)) % 2 ? [221, 230, 244] : [235, 241, 250];
    for (let c = 0; c < 3; c++) png.data[p + c] = Math.round(png.data[p + c] * a + background[c] * (1 - a));
    png.data[p + 3] = 255;
  }
  return png;
});
const palette = quantize(frames[0].data, 256);
const gif = GIFEncoder();
for (let i = 0; i < frames.length; i++) {
  const frame = frames[i];
  gif.writeFrame(applyPalette(frame.data, palette), frame.width, frame.height, { palette, delay: i === frames.length - 1 ? 500 : 40, repeat: 0 });
}
gif.finish();
fs.writeFileSync(path.join(__dirname, 'previews/keyboard-demo.gif'), gif.bytes());
console.log(`Encoded ${frames.length} animation frames.`);
