SHELL := /bin/bash
BUNDLE := build/io.github.chadhs.hoverpop
SOURCE := hoverpop-0.1.0

.PHONY: all test render install uninstall dist
all:
	rm -rf -- build/io.github.chadhs.hoverpop
	install -dm755 $(BUNDLE) $(BUNDLE)/i18n
	install -m644 plugin/*.{qml,lua,js,json} $(BUNDLE)/
	install -m644 plugin/i18n/*.json $(BUNDLE)/i18n/
	omarchy plugin validate $(BUNDLE)

test: all
	lua tests/engine.lua
	node tests/service.mjs
	node tests/actions.mjs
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
	    --transform='s,^,$(SOURCE)/,' -I 'gzip -n' -cf $(SOURCE).tar.gz \
	    Makefile README.md hoverpop-plugin plugin tests -C .. LICENSE macos/Tests/HoverPopTests/links.json
