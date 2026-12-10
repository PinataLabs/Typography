// Copyright (c) PinataLabs.
// Licensed under the Apache License, Version 2.0.
// Prints the carets that hb_ot_layout_get_ligature_carets gives for every glyph of a font, as JSON:
// { "harfbuzz": version, "rows": [[glyphId, "h" | "v", weight, [caret, ...]], ...] }.
// generate_ligature_carets_reference.py runs it, because uharfbuzz does not bind that function and harfbuzzjs, which
// compiles the same HarfBuzz to WebAssembly, does.
//
//     node harfbuzz_ligature_carets.mjs <font> <weights as JSON, null for the default instance> <glyph count>
//
// The script loads harfbuzzjs 1.6.4 from the folder that the HARFBUZZJS environment variable names, which holds the
// package (for example node_modules/harfbuzzjs), or else from the usual module lookup.
import { readFileSync } from "node:fs";
import { join } from "node:path";
import { pathToFileURL } from "node:url";

const location = process.env.HARFBUZZJS ? pathToFileURL(join(process.env.HARFBUZZJS, "dist", "index.mjs")).href : "harfbuzzjs";
const { Blob, Face, Font, Direction, Variation, versionString } = await import(location);

const [path, weightsJson, glyphCount] = process.argv.slice(2);
const face = new Face(new Blob(readFileSync(path)));
const rows = [];
for (const weight of JSON.parse(weightsJson)) {
    const font = new Font(face);
    // A scale of one unit per font unit gives the carets in font units.
    font.setScale(face.upem, face.upem);
    if (weight !== null) {
        font.setVariations([new Variation("wght", weight)]);
    }

    for (let glyph = 0; glyph < Number(glyphCount); glyph++) {
        rows.push([glyph, "h", weight, font.getLigatureCarets(Direction.LTR, glyph)]);
        rows.push([glyph, "v", weight, font.getLigatureCarets(Direction.TTB, glyph)]);
    }
}

console.log(JSON.stringify({ harfbuzz: versionString(), rows }));
