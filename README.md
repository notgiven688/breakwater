# Breakwater

Breakwater is a first-person [Jitter2](https://github.com/notgiven688/jitterphysics2)
physics demo set in a freight terminal on a stormy night. Shatter the customs hall,
drive the yard tractors, and fight wooden sentries that turn into physical
ragdolls. Clear the sentries to summon the Colossus and stop the run timer by
bringing it down.

Codex (GPT-6.2 Sol) wrote 100% of Breakwater’s original game code.

![A grenade breaks apart the loading bay, then a shotgun drops a wooden sentry and moves its ragdoll. Both clips show live Jitter2 timings after physics warm-up.](media/breakwater.gif)

- Breakable structures fracture into rigid bodies that can split again. The
  yard and warehouse floor stay solid, and loose drums, carts, and cases tumble intact.
- The cargo net, translucent strip curtain, and hanging chains react to props,
  shotgun hits, and nearby grenade blasts.
- Bullet time slows physics and debris trails. The optional physics overlay
  plots Jitter2 timings for the solver and broad phase.

## Run a packaged build

Choose the archive for your platform under **Assets** on the
[GitHub Releases page](https://github.com/notgiven688/breakwater/releases).

- **Windows x86-64** — extract `Breakwater-windows-x86_64.zip` and open `Breakwater.exe`.
- **Linux x86-64** — extract `Breakwater-linux-x86_64.tar.gz` and run `./Breakwater` from the extracted folder.

## Build and run from source

Install [Godot 4.6.3 .NET](https://godotengine.org/download/archive/4.6.3-stable/)
and the .NET 8 SDK or newer only if you're building from source. Open
`game/project.godot` in Godot and press **F5**.

For an optional Release-mode shortcut, run `./game/start.sh` on Linux or
`.\game\start.cmd` on Windows. Set `GODOT` to your Godot .NET executable
if needed. On Windows, use the `_console.exe` from the Godot download.
For OpenGL, pass `--rendering-method gl_compatibility` to the launcher.

## Controls

| Action | Keyboard and mouse | Gamepad |
| --- | --- | --- |
| Move and look | WASD and mouse | Left and right sticks |
| Jump and sprint | Space and Shift | A and left stick click |
| Fire and reload | Left click and R | RT and X |
| Throw grenade (hold to repeat) | G | RB |
| Hold or toggle bullet time | Right click or T | LT or B |
| Enter or exit a truck | E | Y |
| Drive and brake | WASD and Space | RT, LT, left stick, and A |
| Survey and rebuild | C and Backspace | View and D-pad Right |
| Physics graph and timing view | F2 and F4 | D-pad Left and right stick click |
| Frame-rate counter | F3 | |
| Pause and resume | Esc | Menu |

At normal speed, physics runs at 60 Hz with two Jitter2 substeps per tick. The
physics and frame-rate overlays are off by default.

## Export for Linux and Windows

Install the matching .NET export templates in **Editor → Manage Export Templates**.
Use **Project → Export** to select **Linux x86_64** or **Windows x86_64** and
export a Release build. To build both from a Linux checkout, run these commands
from the repo root with your Godot .NET executable as `godot`.

```sh
project_dir="$PWD/game"
mkdir -p "$project_dir/dist/windows"
godot --headless --path "$project_dir" --import
godot --headless --path "$project_dir" --export-release "Linux x86_64" "$project_dir/dist/Breakwater"
godot --headless --path "$project_dir" --export-release "Windows x86_64" "$project_dir/dist/windows/Breakwater.exe"
```

For a GitHub Release, archive each platform’s export separately and attach both
archives to the same release tag. Include the generated runtime folder, asset
credits, and license notices with each executable.

## Smoke tests

```sh
./game/start.sh --headless -- --smoke-test
```

Swap `--smoke-test` for `--truck-smoke-test`, `--grenade-smoke-test`,
`--curtain-smoke-test`, or `--boss-smoke-test` to check those parts of the demo.

## Source and credits

The Godot project, assets, and JitterDemo mannequin and cloth helpers live in
[`game/`](game). The game uses [Jitter2 2.15.0 from NuGet](https://www.nuget.org/packages/Jitter2/2.15.0).
See [LICENSE](LICENSE),
[Jitter2's third-party notices](https://github.com/notgiven688/jitterphysics2/blob/2.15.0/src/Jitter2/_package/THIRD-PARTY-NOTICES.txt),
and the [asset credits](game/ASSETS.md), also available in the game's **Credits** menu.
