#!/usr/bin/env bash
# Builds iosApp/build/PkhexNative-simulator.zip and an unsigned PkhexNative-unsigned.ipa.
set -euo pipefail
cd "$(dirname "$0")/.."

if ! xcrun --sdk iphoneos --show-sdk-path >/dev/null 2>&1; then
  echo "The iOS SDK was not found. It comes with full Xcode, not the command line tools." >&2
  echo "Install Xcode, or run the Build workflow on GitHub with iOS ticked." >&2
  exit 1
fi

gradle -Pios=true :core:iosFramework :shared:assembleSharedReleaseXCFramework

cd iosApp
# Compose looks for its resources here, because a static framework cannot bring its own.
resources=compose-resources/composeResources/app.pkhexnative.resources
rm -rf compose-resources
mkdir -p "$resources"
if [ -d ../core/out/sprites/files ]; then cp -R ../core/out/sprites/files "$resources/"; fi
xcodegen generate
rm -rf build
build() {
  xcodebuild -project PkhexNative.xcodeproj -scheme PkhexNative -configuration Release \
    -derivedDataPath build/derived -destination "$1" CODE_SIGNING_ALLOWED=NO build
}
build "generic/platform=iOS Simulator"
build "generic/platform=iOS"

products=build/derived/Build/Products
ditto -c -k --keepParent "$products/Release-iphonesimulator/PkhexNative.app" build/PkhexNative-simulator.zip
mkdir -p build/ipa/Payload
cp -R "$products/Release-iphoneos/PkhexNative.app" build/ipa/Payload/
(cd build/ipa && ditto -c -k --keepParent Payload ../PkhexNative-unsigned.ipa)
ls -lh build/*.zip build/*.ipa
