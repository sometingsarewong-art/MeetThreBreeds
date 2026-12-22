#!/usr/bin/env bash
set -euo pipefail

# An optional first argument overrides the local Docker URL.
base_url="${1:-http://127.0.0.1:8080}"
base_url="${base_url%/}"

# Docker can start the container before ASP.NET Core is listening.
echo "Waiting for $base_url to become ready..."
curl -fsSv --retry 10 --retry-delay 2 --retry-connrefused \
	--max-time 5 --output /dev/null "$base_url/"

# Check each route for exactly HTTP 200, including the homepage.
for endpoint in / /api/breeds /api/listings; do
	echo "Testing $endpoint"
	status=$(curl -sS --max-time 5 --output /dev/null \
		--write-out '%{http_code}' "$base_url$endpoint")

	if [[ "$status" != "200" ]]; then
		echo "FAILED: $endpoint returned HTTP $status (expected 200)" >&2
		exit 1
	fi

	echo "PASSED: $endpoint returned HTTP $status"
done

echo "All smoke tests passed."
