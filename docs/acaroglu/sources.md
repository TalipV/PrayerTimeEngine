# Sources

## Files (not in this repository)

None of the sources is part of this repository. The two documents are public:

- **Dissertation PDF** (400 pages, born-digital), `dissertation_acaroglu_harun.pdf`:
  <https://edoc.hu-berlin.de/items/dc51aa54-0c46-46c9-85b8-9c1ec6f12b19>.
  Printed page = PDF page − 26.
- **Author's corrections** (8 pages), "Corrections to the first edition":
  <https://cdn.shopify.com/s/files/1/0910/5486/6807/files/Corrections_to_the_first_edition.pdf?v=1756151837>.
  Errata list of the book edition; gives **book** page numbers, not dissertation pages.
- **Text of the dissertation, one Markdown file per PDF page** (`pNNN.md`, corrections put in
  place), with an `errata.json` that lists every correction with its PDF page.
- **Handoff document** that started this work (2026-12-01).

## How to read them

Running text and footnotes of the `.md` files are reliable. **Equations, tables and figure labels
are broken in the text layer.** Every formula and table in [specification.md](specification.md)
was read from a rendered page image, not from the text.

Render pages with PyMuPDF:

```python
import pymupdf
doc = pymupdf.open(pdf)
doc[n - 1].get_pixmap(dpi=110).save(f"p{n}.png")   # n = PDF page
```

## Page references in these notes

"PDF 153" means PDF page 153 (printed page 127). Equation numbers are the dissertation's.

## Chapter map (PDF pages)

| PDF pages | Content |
|---|---|
| 33-90 | 2 Legal rulings on prayer times, per school |
| 91-146 | 3 Prayer times at high latitudes (legal discussion) |
| 147-186 | 4 Calculation of solar altitudes: standard algorithm (149), tamkīn (160) |
| 187-238 | 5 Solar altitudes of prayer times |
| 239-250 | 6 Applying the algorithm: latitude zones, taqdīr, Berlin example |
| 311-330 | Appendix B: Table B.1, Berlin 2024 |
