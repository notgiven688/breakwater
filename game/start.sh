#!/bin/sh
set -eu

project_dir=$(CDPATH='' cd -- "$(dirname -- "$0")" && pwd)
godot=${GODOT:-"$HOME/.local/opt/Godot_v4.6.3-stable_mono_linux_x86_64/Godot_v4.6.3-stable_mono_linux.x86_64"}
if [ -z "${GODOT:-}" ] && [ ! -x "$godot" ]; then
    godot=$(command -v godot-mono || command -v godot || true)
fi
if [ -z "$godot" ] || ! command -v "$godot" >/dev/null 2>&1; then
    printf '%s\n' 'Set GODOT to the path to your Godot .NET executable.' >&2
    exit 1
fi
case $("$godot" --version) in
    *mono*) ;;
    *)
        printf '%s\n' 'Breakwater requires the .NET (Mono) build of Godot.' >&2
        exit 1
        ;;
esac

dotnet build "$project_dir/Faultline.csproj" --configuration Release --nologo

# Godot loads assemblies from bin/Debug when launching an unpackaged project.
managed_bin="$project_dir/.godot/mono/temp/bin"
mkdir -p "$managed_bin/Debug"
cp -R --remove-destination "$managed_bin/Release/." "$managed_bin/Debug/"

"$godot" --headless --path "$project_dir" --import
exec "$godot" --path "$project_dir" "$@"
