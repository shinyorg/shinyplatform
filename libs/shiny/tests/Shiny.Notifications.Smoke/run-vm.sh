#!/bin/bash
# Runs the smoke app in a Parallels VM from a Mac, without touching the screen:
#   libs/shiny/tests/Shiny.Notifications.Smoke/run-vm.sh windows|linux
# Mirrors the monorepo's top-level files (the shared Directory.Build.props, Directory.Packages.props, nuget.config)
# and libs/shiny onto the VM's own disk (no bin/obj/.git), then builds and runs it in the signed-in desktop session.
# Run it from anywhere inside the monorepo. Assumes ~/Desktop/dev is shared into the VM as "dev" (\\Mac\dev,
# /media/psf/dev) and the VM signs in at boot. Override the VM names with SMOKE_WINDOWS_VM / SMOKE_LINUX_VM.
set -euo pipefail

ROOT="$(git -C "$(dirname "$0")" rev-parse --show-toplevel)"
REPO_REL="${ROOT#$HOME/Desktop/dev/}"
[ "$REPO_REL" != "$ROOT" ] || { echo "the monorepo must be under ~/Desktop/dev"; exit 1; }
APP=libs/shiny/tests/Shiny.Notifications.Smoke

case "${1:-}" in
  windows)
    VM="${SMOKE_WINDOWS_VM:-Windows 11}"
    WIN_REL="${REPO_REL//\//\\}"
    WIN_APP="${APP//\//\\}"
    # robocopy without /S copies only the top-level files; no -macos workload exists on Windows
    prlctl exec "$VM" --current-user cmd /c "robocopy \\\\Mac\\dev\\$WIN_REL C:\\work\\shinyplatform /NFL /NDL /NJH /NJS /NP >nul & robocopy \\\\Mac\\dev\\$WIN_REL\\libs\\shiny C:\\work\\shinyplatform\\libs\\shiny /MIR /XD bin obj node_modules /NFL /NDL /NJH /NJS /NP >nul & cd /d C:\\work\\shinyplatform\\$WIN_APP && dotnet build -p:MacOsTarget= -v:q -nologo && dotnet run --no-build"
    ;;
  linux)
    VM="${SMOKE_LINUX_VM:-Ubuntu}"
    # prlctl exec runs as root - run as the desktop user on its session bus
    prlctl exec "$VM" "sudo -u parallels bash -lc 'export DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus XDG_RUNTIME_DIR=/run/user/1000; mkdir -p ~/work/shinyplatform/libs && find /media/psf/dev/$REPO_REL -maxdepth 1 -type f -exec cp {} ~/work/shinyplatform/ \; && rsync -a --delete --exclude bin --exclude obj --exclude node_modules /media/psf/dev/$REPO_REL/libs/shiny/ ~/work/shinyplatform/libs/shiny/ && cd ~/work/shinyplatform/$APP && dotnet build -p:AndroidTarget= -v:q -nologo && dotnet run --no-build'"
    ;;
  *)
    echo "usage: $0 windows|linux"; exit 1
    ;;
esac
