SHELL := /bin/bash
CARGO := cargo
HELPER := helper/target/release/hoverpop-helper
BUNDLE := build/io.github.chadhs.hoverpop
SOURCE := hoverpop-0.1.0
CARGO_FLAGS := --manifest-path helper/Cargo.toml --locked --target-dir helper/target

.PHONY: all test render install uninstall dist
all:
	$(CARGO) build $(CARGO_FLAGS) --release
	rm -rf -- build/io.github.chadhs.hoverpop
	install -dm755 $(BUNDLE) $(BUNDLE)/i18n
	install -m644 plugin/*.{qml,lua,js,json} $(BUNDLE)/
	install -m644 plugin/i18n/*.json $(BUNDLE)/i18n/
	install -m755 $(HELPER) $(BUNDLE)/
	omarchy plugin validate $(BUNDLE)

test: all
	$(CARGO) test $(CARGO_FLAGS)
	lua tests/engine.lua
	node tests/service.mjs
	timeout 10 python3 -B tests/bus.py
	bash tests/install.sh

render:
	bash tests/render.sh

install: all
	bash hoverpop-plugin install "$(CURDIR)/$(BUNDLE)"

uninstall:
	bash hoverpop-plugin uninstall

# Local source archive for makepkg, including the repository license.
dist:
	tar --sort=name --mtime=@0 --owner=0 --group=0 --numeric-owner --mode=u+rwX,go+rX,go-w \
	    --transform='s,^,$(SOURCE)/,' --exclude=__pycache__ -I 'gzip -n' -cf $(SOURCE).tar.gz \
	    Makefile README.md hoverpop-plugin plugin tests helper/Cargo.{toml,lock} helper/src -C .. LICENSE
