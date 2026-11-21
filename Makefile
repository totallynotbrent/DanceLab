.PHONY: local test-native-test-suite
.DEFAULT_GOAL := local
include $(wildcard tools/native-tests/rules.makefrag)

local:
	bash scripts/package_native_launcher.sh

test-local-chooser:
	python3 -m pytest tools/tests -q
ifdef PYTHON_NATIVE_TEST_SUITE_EXCLUDE
	@echo Stand-alone Android/on-device desktop suites not executed
endif
