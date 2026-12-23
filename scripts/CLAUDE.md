# Scripts

- Scripts source `scripts/common.sh` (all but `clean-binaries.sh`): use its helpers (`log_*`, `activate_mise`, `detect_java_versions`, `check_docker`, `docker_compose`, `wait_for_ready`, `delete_queue`, `unbind_queue`) rather than new copies.
- Call Docker Compose through `docker_compose` (it accepts the plugin or standalone `docker-compose`), never `docker compose` directly.
- Run Java builds with `mise exec "java@$JAVA_21_VERSION" --` / `java@$JAVA_25_VERSION` (set by `detect_java_versions`); don't use `mise use`, which writes the version into a mise config file.
- Scripts must run from any directory: resolve `ROOT_DIR` from `BASH_SOURCE` and use paths relative to it.
- In `run-all-tests.sh` a service that fails to build or test goes into `FAILED_SERVICES` and the run continues; it exits 1 at the end. A tester exit 4 (API test aborted, reports saved) goes into `PARTIAL_SERVICES` instead; with no failures the script exits 4. Keep that, don't `exit` on a service failure.
- A tested service's queue is deleted only when its test passes; a failed one keeps its queue for debugging.
- Check a script still parses: `bash -n <script>`; the ones with options print them with `--help` (`run-all-tests.sh`, `test-all-builds.sh`, `setup-environment.sh`, `uninstall-environment.sh`).
