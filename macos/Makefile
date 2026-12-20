.PHONY: app test

APP := ../build/HoverPop.app/Contents
SIGN_IDENTITY ?= -

app: ../build/HoverPop.icns
	swift build -c release
	mkdir -p "$(APP)/MacOS" "$(APP)/Resources"
	cp Resources/Info.plist "$(APP)"
	cp ../LICENSE ../build/HoverPop.icns "$(APP)/Resources"
	cp "$$(swift build -c release --show-bin-path)/HoverPop" "$(APP)/MacOS"
	codesign --force --sign "$(SIGN_IDENTITY)" ../build/HoverPop.app
	codesign --verify --strict ../build/HoverPop.app

../build/HoverPop.icns: Resources/HoverPop.svg
	mkdir -p ../build/HoverPop.iconset
	@for size in 16 32 128 256 512; do \
		for scale in 1 2; do \
			suffix=""; if [ "$$scale" = 2 ]; then suffix="@2x"; fi; \
			px=$$((size * scale)); \
			sips -s format png -z "$$px" "$$px" "$<" \
				--out "../build/HoverPop.iconset/icon_$${size}x$${size}$${suffix}.png" >/dev/null || exit 1; \
		done; \
	done
	iconutil -c icns ../build/HoverPop.iconset -o "$@"

test:
	swift test
