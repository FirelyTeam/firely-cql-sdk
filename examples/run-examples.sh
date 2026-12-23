#!/usr/bin/env bash
# Script: run-examples.sh
# Description: Build CqlSdkExamples and run each of its examples, one by one, with --no-explorer.
#              The examples are the codes in the switch of CqlSdkExamples/Program.cs, except 000,
#              which runs them all and waits for Enter after each. An example fails when it exits
#              with a non-zero code; the script runs the rest, then exits 1 if any failed.
# Usage: ./run-examples.sh [--configuration <Release|Debug>] [--no-build] [<code>...]

set -euo pipefail

CONFIGURATION="Release"
NO_BUILD=0
CODES=()

while [[ $# -gt 0 ]]; do
    case $1 in
        --configuration)
            if [[ $# -lt 2 ]]; then echo "--configuration needs a value" >&2; exit 1; fi
            CONFIGURATION="$2"; shift 2 ;;
        --no-build) NO_BUILD=1; shift ;;
        --help)
            echo "Usage: $0 [--configuration <Release|Debug>] [--no-build] [<code>...]"
            exit 0
            ;;
        --*) echo "Unknown option: $1. Usage: $0 [--configuration <Release|Debug>] [--no-build] [<code>...]" >&2; exit 1 ;;
        *) CODES+=("$1"); shift ;;
    esac
done

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_DIR="$SCRIPT_DIR/CqlSdkExamples"
PROJECT="$PROJECT_DIR/CqlSdkExamples.csproj"

if [[ $NO_BUILD -eq 0 ]]; then
    dotnet build "$PROJECT" --configuration "$CONFIGURATION"
fi

DLL="$(find "$PROJECT_DIR/bin/$CONFIGURATION" -name CqlSdkExamples.dll -print 2>/dev/null | head -n 1)"
if [[ -z "$DLL" ]]; then
    echo "CqlSdkExamples.dll not found under $PROJECT_DIR/bin/$CONFIGURATION" >&2
    exit 1
fi

EXAMPLES=()
while IFS= read -r code; do
    [[ "$code" != "000" ]] && EXAMPLES+=("$code")
done < <(grep -oE 'case "[0-9]{3}"' "$PROJECT_DIR/Program.cs" | grep -oE '[0-9]{3}')
if [[ ${#EXAMPLES[@]} -eq 0 ]]; then
    echo "No example codes found in $PROJECT_DIR/Program.cs" >&2
    exit 1
fi

if [[ ${#CODES[@]} -eq 0 ]]; then
    CODES=("${EXAMPLES[@]}")
else
    # The program does nothing for a code it does not know, and exits 0.
    for code in "${CODES[@]}"; do
        if [[ " ${EXAMPLES[*]} " != *" $code "* ]]; then
            echo "Not an example code: $code" >&2
            exit 1
        fi
    done
fi

# Examples that cannot run here, each with its reason, as [<code>]="<reason>". None, at present.
declare -A SKIP=()

FAILED=()
cd "$(dirname "$DLL")"
for code in "${CODES[@]}"; do
    if [[ -n "${SKIP[$code]+x}" ]]; then
        echo "===== Example $code skipped: ${SKIP[$code]} ====="
        continue
    fi
    echo "===== Example $code ====="
    if ! dotnet "$DLL" "$code" --no-explorer; then
        echo "===== Example $code failed ====="
        FAILED+=("$code")
    fi
done

if [[ ${#FAILED[@]} -gt 0 ]]; then
    echo "${#FAILED[@]} of ${#CODES[@]} examples failed: ${FAILED[*]}" >&2
    exit 1
fi
echo "All ${#CODES[@]} examples ran: ${CODES[*]}"
