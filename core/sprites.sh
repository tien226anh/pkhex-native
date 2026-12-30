#!/usr/bin/env bash
# Downloads the pictures PKHeX uses into core/out/sprites, which git ignores. The app works without them.
# They are Nintendo's artwork, so they are not part of this repository.
set -euo pipefail

version=26.12.02 # keep in step with the PKHeX.Core package
out="$(cd "$(dirname "$0")" && pwd)/out/sprites"
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

git -c advice.detachedHead=false clone --quiet --depth 1 --branch "$version" --filter=blob:none --sparse \
    https://github.com/kwsch/PKHeX.git "$work/pkhex"
git -C "$work/pkhex" sparse-checkout set PKHeX.Drawing.PokeSprite/Resources/img PKHeX.Drawing.Misc/Resources/img/types

img="$work/pkhex/PKHeX.Drawing.PokeSprite/Resources/img"
types="$work/pkhex/PKHeX.Drawing.Misc/Resources/img/types"
new="$work/new"
mkdir -p "$new"/{pokemon,item,ball,type}

# rename <folder> <prefix> <target>: copies pictures without their prefix. Those that are already there stay.
rename() {
    local file name
    for file in "$1/$2"*.png; do
        name="${file##*/}"
        name="${name#"$2"}"
        [ -e "$3/$name" ] || cp "$file" "$3/$name"
    done
}
rename "$img/Big Pokemon Sprites" b_ "$new/pokemon"
rename "$img/Big Shiny Sprites" b_ "$new/pokemon"
# The first set lacks some forms and all of generation 9.
rename "$img/Legends Arceus Sprites" c_ "$new/pokemon"
rename "$img/Legends Arceus Shiny Sprites" c_ "$new/pokemon"
rename "$img/Artwork Pokemon Sprites" a_ "$new/pokemon"
rename "$img/Artwork Shiny Sprites" a_ "$new/pokemon"
rename "$img/Big Items" bitem_ "$new/item"
mv "$new/pokemon/egg.png" "$new/item/egg.png"
rename "$img/ball" _ball "$new/ball"
rename "$types/square" type_icon_ "$new/type"

rm -rf "$out"
mkdir -p "$out/files"
mv "$new" "$out/files/sprites"
echo "$(find "$out" -name '*.png' | wc -l | tr -d ' ') pictures are in core/out/sprites."
