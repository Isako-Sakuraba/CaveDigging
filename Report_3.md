# Report 3 — Cave Digging

Egor Malkov

## Introduction

The goal was to make a 2D mining game with a different cave layout for each seed. Cellular automata shape the cave, diffusion-limited aggregation spreads a parasite through it, and Voronoi textures give the rock its appearance. The soundtrack changes as the player gets closer to the parasite.

**Engine** — Unity 6.6  
**Taxonomy** — Runtime generation, automatic, configurable, seed-based cave layout.  
**Code** — GitHub repository.

## Cellular Automata (CA)

The cave starts as a two-dimensional grid. Each cell is randomly filled with rock using the cave seed. In the main scene, the grid is 256 × 128 and the starting chance of rock is 52%.

The generator runs four passes. For each cell, it counts the rock cells in a 5 × 5 square around it, excluding the center. If the count is at least 13, the cell becomes rock. Otherwise it becomes empty. Each pass reads a copy of the previous grid, so the order of updates has no effect.

For example, if 14 of the 24 neighbors are rock, the cell becomes solid on the next pass. A cell surrounded by just 12 rock neighbors becomes air. At the edges of the map, the rule counts only neighbors inside the grid.

| Setting | Effect on the cave |
| --- | --- |
| Initial rock chance | A higher chance creates a denser starting grid. |
| Neighborhood radius | A wider neighborhood makes each update depend on a larger area. |
| Rock threshold | Requiring more rock neighbors makes it easier for cells to become air. |
| Number of passes | More passes give small pockets and isolated rocks more time to disappear. |

### From Grid to Cave

The CA pass gives the cave larger rock masses and open pockets. The next stages place gold and ruby clusters in the rock, blur the density field and add a bedrock border. Blurring creates intermediate density values along the walls. Marching Squares uses those values to trace the rock boundary and build the cave mesh.

The grid is stored in chunks. When the player digs, the affected geometry and collision can be rebuilt around the changed area. The same density data therefore controls both what the player sees and where they can move.

<div style="break-before: page; page-break-before: always;"></div>

## Diffusion-Limited Aggregation (DLA)

DLA is used for the parasite. Growth starts at nests. A walker spawns at a random distance from a nest and moves in random steps, with a chance of stepping toward the closest nest.

### Nest Placement

During cave generation, the game records possible nest locations at gold and ruby cluster centers. It chooses locations using the cave seed. If the player mines a selected center and lowers its density, that spot is queued for a nest. The game waits for the collision update before trying to place it, so the growth system checks the newly opened space.

### Walker and Attachment

1. Pick a nest and spawn a walker at a random angle and distance from it.
2. Move the walker by one step, then look for existing growth points in nearby spatial chunks.
3. Try the nearest valid parent. Both endpoints must be clear of rock, and a linecast checks that the branch would also be clear.
4. Enforce a minimum distance between points. If the position is too close to its parent, move it outward and check that it still has enough space from the rest of the growth.
5. Add a point and an edge on success. Replace the walker if it reaches its step limit.

Each successful attachment gives later walkers another point to attach to. This is what produces branches from a single nest. The cave walls limit where branches can form, while new openings from mining give the parasite more room to grow.

The simulation runs during gameplay with a limit on walker steps per frame. The spatial grid keeps each attachment check local. The saved edges are also used to measure how close the player is to the parasite, which feeds into the music.

## Generation Pipeline

```text
Cave seed → Random grid → CA passes → Ore and walls → Cave mesh
Mine selected ore → Expose nest → Walk and attach → Grow branch
```

<div style="break-before: page; page-break-before: always;"></div>

## Voronoi Textures

Voronoi is used to generate the textures for stone, bedrock, gold, ruby and the cave background. The generator places one randomly offset site in each square of a regular grid. The seed and grid coordinates determine each site's position and color, so the same settings reproduce the same pattern.

### Cells and Edges

For each pixel, the generator checks nearby sites and keeps the distances to the two closest ones. The closest site owns the pixel and supplies its base color. Pixels grouped around the same site form one irregular patch.

> Edge gap = distance to the second-closest site − distance to the closest site

A pixel near a border is almost equally close to both sites, so the gap is small. The generator darkens these pixels. Border width controls how far that darkening reaches into a cell, and border strength controls how dark it gets. For gold and ruby, the generator picks some cells to receive an ore color and applies it only where the gap exceeds the ore inset. This leaves a strip of rock around each highlight.

### Seamless Tiling

The cave mesh and background use repeating textures. When the generator checks sites beyond the edge of the texture, it wraps their grid indices to the opposite side and offsets their positions by one tile. For example, a pixel at the right edge can see a copy of a site from the left edge just beyond the tile. This lets the same cell continue across the seam.

| Preset setting | Effect |
| --- | --- |
| Cell density | More sites produce smaller rock patches. |
| Base and secondary colors | Give each material its own palette. |
| Color variation | Changes how strongly neighboring patches differ. |
| Ore amount and inset | Control how often highlights appear and how far they sit from cell borders. |

<div style="break-before: page; page-break-before: always;"></div>

## Markov Chain Music

### Proposed Markov Model

The Markov version would choose each melody note using the previous pitch and the chord at that beat. For each chord, a transition table would store the weights from the current pitch to possible next pitches. A larger weight makes a transition more likely. Using the chord to choose the table keeps the melody in the harmony as the loop moves from one chord to the next.

For example, a row for A4 over Am could look like this:

| Next pitch | Weight | Chance |
| --- | ---: | ---: |
| A4 | 2 | 25% |
| C5 | 4 | 50% |
| E4 | 2 | 25% |

The probabilities come from dividing each weight by the row total. A seeded random draw picks the next note, which becomes the state for the following beat. The rows can give small moves higher weights and assign zero weight to leaps beyond five semitones. A separate ending rule could keep the last note of each phrase stable.

### Music in the Current Build

The current melody uses a seeded phrase search over a 16-bar loop with Am, F, Dm and Em. It starts with a target melody shape for each bar and tries chord tones one beat at a time. It checks the bass intervals, limits jumps to five semitones and scores phrases by how closely they follow the target. Most of the theme is repeated, with small changes in the response bars.

The game synthesizes four tracks and starts them together. The tension track plays two shorter notes for each melody note, which makes it sound more urgent at the same tempo. As the player approaches a parasite branch, the melody and percussion fade down and the tension track fades in. The bass stays steady, so the loop keeps its rhythm through the transition.
