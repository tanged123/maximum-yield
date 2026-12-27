"""Draws symbols.png and symbols.txt from icons.py. Needs Node with Playwright: python3 symbols/build.py"""
import pathlib
import subprocess
import tempfile

import icons

HERE = pathlib.Path(__file__).parent
SIZE, COLUMNS = 128, 8

SHOOT = """
const { chromium } = require('playwright');
(async () => {
  const [page_, out, width, height] = process.argv.slice(2);
  const browser = await chromium.launch();
  const page = await browser.newPage({ viewport: { width: +width, height: +height } });
  await page.goto('file://' + page_);
  await page.screenshot({ path: out, omitBackground: true });
  await browser.close();
})();
"""


def main():
    symbols = {**icons.V, **icons.S}
    rows = -(-len(symbols) // COLUMNS)
    cells = "".join(
        f'<div style="position:absolute;left:{i % COLUMNS * SIZE}px;top:{i // COLUMNS * SIZE}px;line-height:0">'
        + icons.svg(ops, SIZE, "#fff", f"m{i}") + "</div>"
        for i, ops in enumerate(symbols.values()))
    with tempfile.TemporaryDirectory() as work:
        page, script = pathlib.Path(work, "page.html"), pathlib.Path(work, "shoot.js")
        page.write_text(f'<body style="margin:0;background:transparent">{cells}')
        script.write_text(SHOOT)
        subprocess.run(["node", script, page, HERE / "symbols.png", str(COLUMNS * SIZE), str(rows * SIZE)], check=True)
    (HERE / "symbols.txt").write_text("\n".join(symbols) + "\n")


if __name__ == "__main__":
    main()
