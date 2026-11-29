# Papers, Please lessons against the build (gameplay-progression-13)

Source of the lessons: memory note design-papers-please-lessons (Saleh, 2026-09-30).
Source of the features: docs/FEATURES.md. State: 2026-11-29.
Lesson 8 (consequences as plain text) is dropped by Saleh. It has no row.
Status words: DONE (in the build, tested), CHANGING (Saleh rebuilt it later), PARTLY (a part is open), NOT CHECKED (no test found).
This table lists the tests by file name. It does not run them.

## General lessons

| Lesson | Feature today | Test | Status |
|---|---|---|---|
| 1. The desk is the interface; the PC is part of the desk | Desk-first redesign; the PC case screen is the Lens screen (D68 era) | DeskPapersTests, DeskArrangementTests | CHANGING (the desk is being rebuilt) |
| 2. The player points; the game only confirms | Lens: the player drags; the PC confirms. No auto flag | DiscrepancyLogTests | DONE |
| 3. A found discrepancy becomes a wheel question | Findings raise a question on the dialogue wheel | DiscrepancyLogTests | DONE |
| 4. One new rule or check per day, told in the morning | Day plans, Bureau memo with the day's bulletin | DayPacingTests, DayPlansTests, MorningPaperTests | DONE |
| 5. The shift report shows the speed against accuracy trade | Shift ledger (results panel) | ShiftReportTests | DONE |
| 6. The citation slip names the rule and the value; the first mistake is free | Citation slip | CitationSlipTests, CitationsTests | DONE |
| 7. Moral choices use the same verbs (stamp, wheel) | Stamps and the wheel only; no special UI | none found | NOT CHECKED |
| 9. Personality in two lines; a denied traveller returns | Returning travellers | ReturnsTests | DONE |
| 10. The morning paper traces each headline to a traveller | Morning paper story lines; the news archive | MorningPaperTests, NewsArchiveTests | PARTLY (the day 1 paper has quiet news only) |

## Document lessons

| Lesson | Feature today | Test | Status |
|---|---|---|---|
| D1. Each document type has its own silhouette | Document design: size, colour band, shape per type | DocumentDesignTests | DONE |
| D2. Fixed field positions per type | Art layout per type, also under culture themes | DocumentDesignTests | DONE |
| D3. Every field is checkable or a decoy | Discrepancy log and fault canon | DiscrepancyLogTests | DONE |
| D4. Seals and emblems are checked against the reference book | Forgeries and seals | ForgeryTests | DONE |
| D5. Reference books are compared like papers | Rulebook folder and workbench compare | none found | NOT CHECKED |
| D6. A physical, cramped desk | Desk with true paper proportions (D65, D66, D67, D68) | DeskObstaclesTests, DeskGeometryTests | CHANGING |
| D7. Documents arrive one day at a time | Paper per day on the shelf and the desk | DayPacingTests | DONE |
| D8. The photo against the person | Looks and photo mismatches | LooksTests | DONE |
| D9. A published canon of fault types | Fault canon per document | ForgeryTests | DONE |
| D10. The transcript and the date are documents too | Transcript and date on the workbench | none found | NOT CHECKED |

## Open
- Three rows have no test file by name. Find the test or write one before the row is DONE.
- Re-check rows 1, D6 after the desk rebuild.
