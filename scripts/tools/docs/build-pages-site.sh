#!/bin/bash

# Builds the GitHub Pages site of the performance tester's how-it-works pages:
#   <out>/index.html                  a page listing every slice, with its preview
#   <out>/<Slice>/index.html          the slice's how-it-works.html, unchanged
#   <out>/<Slice>/preview-*.webp      its previews, when they exist
# The .github/workflows/how-it-works-pages.yml workflow runs it and deploys <out>.
# Usage: build-pages-site.sh [out-dir]   (default: _site, relative to the repository root)

set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/../../.." && pwd)"
cd "$ROOT_DIR"
source "$ROOT_DIR/scripts/common.sh"

OUT="${1:-_site}"
REPO_URL="https://github.com/JoanComasFdz/reference-service-techstack-comparison"

rm -rf "$OUT"
mkdir -p "$OUT"

# Keeps the first sentence, drops Markdown links' targets, escapes HTML and turns `code` into <code>code</code>.
to_html() {
    sed -e 's/\. [A-Z].*/./' -e 's/\[\([^]]*\)\]([^)]*)/\1/g' -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g' -e 's/`\([^`]*\)`/<code>\1<\/code>/g'
}

cards=""
count=0
for page in performance-tester-dotnet/src/PerformanceTester.*/how-it-works.html; do
    dir="$(dirname "$page")"
    slice="${dir##*/PerformanceTester.}"
    mkdir -p "$OUT/$slice"
    cp "$page" "$OUT/$slice/index.html"

    preview=""
    if [ -f "$dir/how-it-works-preview-light.webp" ] && [ -f "$dir/how-it-works-preview-dark.webp" ]; then
        cp "$dir/how-it-works-preview-light.webp" "$OUT/$slice/preview-light.webp"
        cp "$dir/how-it-works-preview-dark.webp" "$OUT/$slice/preview-dark.webp"
        preview="<picture><source media=\"(prefers-color-scheme: dark)\" srcset=\"$slice/preview-dark.webp\"><img src=\"$slice/preview-light.webp\" alt=\"\" loading=\"lazy\"></picture>"
    fi

    # The first sentence of the README's first paragraph says what the slice does.
    summary="$(awk 'NR > 1 && NF { print; exit }' "$dir/README.md" | to_html)"

    cards+="
    <a class=\"card\" href=\"$slice/\">
      $preview
      <h2>$slice</h2>
      <p>$summary</p>
    </a>"
    count=$((count + 1))
done

if [ "$count" -eq 0 ]; then
    log_error "No how-it-works.html found under performance-tester-dotnet/src/"
    exit 1
fi

cat > "$OUT/index.html" <<EOF
<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>How the performance tester works</title>
<style>
  :root { --bg: #f7f8fa; --card: #ffffff; --text: #1d2330; --muted: #5b6475; --border: #dfe3ea; --accent: #3b6fd8; }
  @media (prefers-color-scheme: dark) {
    :root { --bg: #10131a; --card: #191d26; --text: #e6e9ef; --muted: #9aa3b5; --border: #2c3240; --accent: #8fb0f5; }
  }
  * { box-sizing: border-box; }
  body { margin: 0; background: var(--bg); color: var(--text); font: 16px/1.5 system-ui, -apple-system, "Segoe UI", sans-serif; }
  main { max-width: 1100px; margin: 0 auto; padding: 32px 16px 48px; }
  h1 { margin: 0 0 8px; font-size: 1.8rem; }
  .lede { margin: 0 0 28px; color: var(--muted); max-width: 70ch; }
  a { color: var(--accent); }
  .grid { display: grid; grid-template-columns: repeat(auto-fill, minmax(300px, 1fr)); gap: 16px; }
  .card { display: block; background: var(--card); border: 1px solid var(--border); border-radius: 10px; padding: 14px; color: inherit; text-decoration: none; }
  .card:hover, .card:focus-visible { border-color: var(--accent); }
  .card img { display: block; width: 100%; height: 170px; object-fit: cover; object-position: top; border-radius: 6px; }
  .card h2 { margin: 12px 0 4px; font-size: 1.1rem; color: var(--accent); }
  .card p { margin: 0; font-size: 0.9rem; color: var(--muted); }
  code { font-family: ui-monospace, SFMono-Regular, Menlo, monospace; font-size: 0.85em; }
  footer { margin-top: 32px; font-size: 0.9rem; color: var(--muted); }
</style>
</head>
<body>
<main>
  <h1>How the performance tester works</h1>
  <p class="lede">Animated, interactive walkthroughs of each slice of the
    <a href="$REPO_URL/tree/main/performance-tester-dotnet">.NET performance tester</a> that benchmarks the
    <a href="$REPO_URL">reference service implementations</a>.</p>
  <div class="grid">$cards
  </div>
  <footer>Each page is the slice's <code>how-it-works.html</code>, published from <code>main</code>.</footer>
</main>
</body>
</html>
EOF

log_success "Built $count pages into $OUT/"
