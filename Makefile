.PHONY: app test

APP := build/HoverClip.app/Contents
SIGN_IDENTITY ?= -

app: build/HoverClip.icns
	swift build -c release
	mkdir -p "$(APP)/MacOS" "$(APP)/Resources"
	cp Resources/Info.plist "$(APP)"
	cp LICENSE build/HoverClip.icns "$(APP)/Resources"
	cp "$$(swift build -c release --show-bin-path)/HoverClip" "$(APP)/MacOS"
	codesign --force --sign "$(SIGN_IDENTITY)" build/HoverClip.app
	codesign --verify --strict build/HoverClip.app

build/HoverClip.icns: Resources/HoverClip.svg
	mkdir -p build/HoverClip.iconset
	@for size in 16 32 128 256 512; do \
		for scale in 1 2; do \
			suffix=""; if [ "$$scale" = 2 ]; then suffix="@2x"; fi; \
			px=$$((size * scale)); \
			sips -s format png -z "$$px" "$$px" "$<" \
				--out "build/HoverClip.iconset/icon_$${size}x$${size}$${suffix}.png" >/dev/null || exit 1; \
		done; \
	done
	iconutil -c icns build/HoverClip.iconset -o "$@"

test:
	swift test
