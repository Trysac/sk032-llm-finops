#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
'dotnet' 'restore' 'Library.sln' '--locked-mode'
'dotnet' 'run' '--project' 'scripts/Check' '--'
