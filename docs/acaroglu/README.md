# Local prayer time calculation after Acaroğlu

Working notes for the feature branch `feature/acaroglu-prayer-time-calculation`: a local, offline
dynamic prayer time provider that follows Harun Acaroğlu's dissertation *The Calculation of Islamic
Prayer Times According to the Four Sunnī Schools* (Humboldt-Universität zu Berlin, 2024/2025) and
the author's later corrections.

| File | Content |
|---|---|
| [provenance.md](provenance.md) | **Start here for "where does this come from?"**: one row per rule, number and choice, with its origin: dissertation (equation, PDF page), errata, finding, Talip, Claude. |
| [decisions.md](decisions.md) | Every decision, who made it, when and why. Add new entries at the end; never rewrite old ones, supersede them. |
| [specification.md](specification.md) | The algorithm as read from the dissertation's page images: formulas with equation numbers, inputs, corrections, rounding, zones. |
| [opposite-extremes.md](opposite-extremes.md) | The other extreme time of every phenomenon (earliest instead of latest and the other way round): for every time what is the dissertation's and what is our own derivation. |
| [findings.md](findings.md) | What the prototype showed against the dissertation's own tables: misprints, rounding, regimes. Takes precedence over the specification. |
| [prototype/prototype.py](prototype/prototype.py) | Python prototype that reproduces Table 6.2 and Table B.1 (low-accuracy ephemeris). |
| [testdata/](testdata/) | Table B.1 as CSV. |
| [open-questions.md](open-questions.md) | Questions that still need an answer from Talip, and things that are unclear in the sources. |
| [sources.md](sources.md) | Where the dissertation, the errata and the text files are, and how to read them. |

Rule for these notes: a statement about the algorithm names its equation number and PDF page. A
statement that is our own reading or assumption says so.

Stricter since D-025: every rule, constant and choice of the provider has a row in
[provenance.md](provenance.md), added in the same change as the code. A page reference is looked
up, not remembered; what could not be checked is marked "not verified". A choice without a source
is marked as Claude's until Talip confirms it.
