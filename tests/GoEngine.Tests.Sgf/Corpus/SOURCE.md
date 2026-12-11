# Corpus sources

Games from Andries Brouwer's database of Go games, <https://homepages.cwi.nl/~aeb/go/games/>.
All files were downloaded on 2026-12-11 and are stored byte for byte; only the file names were changed
(the path below `games/` with `/` replaced by `_`, without `other_sizes/` and `Title/`).

The index page says: "I do not claim any rights on this collection.
The games here are in the public domain."

## Expected values

`CorpusReplayTests` checks each main line against values taken from outside the code, never from the mapper:

- Size: Brouwer's folder name, `other_sizes/NxN/`; a game outside `other_sizes/` is 19x19.
- Handicap and move count: Brouwer's index page for the file, in the column named below. An empty handicap cell
  is 0. `#mv` counts the moves of the main line; no corpus game has a pass, so it equals the record's move count.
  `—`: the index has no such column for the file, and the value is not checked.
- First and last main-line move (colour and point): read by hand from the file text. In `AlphaGo_selfplay_2c.sgf`
  and `AlphaGo_selfplay_3c.sgf` the main line follows the first variation at every branch; its last move (`W[il]`,
  `W[ea]`) differs from the last move of the last variation (`W[hc]`, `W[ck]`).

| File | URL | Size | Handicap | Moves | First / last move |
|---|---|---|---|---|---|
| `9x9_Go_Seigen_1968-08.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/Go_Seigen/1968-08.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_Go_Seigen_1968-09.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/Go_Seigen/1968-09.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_Misc_500-dan-celebration.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/Misc/500-dan-celebration.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_Misc_50th-anniv-NihonKiin.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/Misc/50th-anniv-NihonKiin.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_Misc_IgoFestival2008_6.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/Misc/IgoFestival2008/6.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_Misc_Iyama-6crown_1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/Misc/Iyama-6crown/1.sgf> | folder `other_sizes/9x9/` | — | [index](https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/Misc/Iyama-6crown/index.html) `#mv` | file text |
| `9x9_NHK_NewYear1990_1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/NHK/NewYear1990/1.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_NHK_NewYear2002_1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/NHK/NewYear2002/1.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_ProPairgo_pg2003-d-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/ProPairgo/pg2003-d-1.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `9x9_ProPairgo_pg2004-d-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/9x9/ProPairgo/pg2004-d-1.sgf> | folder `other_sizes/9x9/` | — | — | file text |
| `13x13_2014_1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/13x13/2014/1.sgf> | folder `other_sizes/13x13/` | — | — | file text |
| `13x13_2016_1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/13x13/2016/1.sgf> | folder `other_sizes/13x13/` | — | — | file text |
| `15x15_Otake-vs-Rin.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/15x15/Otake-vs-Rin.sgf> | folder `other_sizes/15x15/` | — | — | file text |
| `17x17_tianyi_1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/17x17/tianyi/1.sgf> | folder `other_sizes/17x17/` | — | [index](https://homepages.cwi.nl/~aeb/go/games/games/other_sizes/17x17/tianyi/index.html) `#mv` | file text |
| `Dosaku_022.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Dosaku/022.sgf> | folder outside `other_sizes/` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Dosaku/index.html) `ha` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Dosaku/index.html) `#mv` | file text |
| `Shusai_Shusai-066.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Shusai/Shusai-066.sgf> | folder outside `other_sizes/` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusai/index.html) `HA` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusai/index.html) `#mv` | file text |
| `Shusaku_004.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/004.sgf> | folder outside `other_sizes/` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/index.html) `ha` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/index.html) `#mv` | file text |
| `Shusaku_007.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/007.sgf> | folder outside `other_sizes/` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/index.html) `ha` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/index.html) `#mv` | file text |
| `Shusaku_126.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/126.sgf> | folder outside `other_sizes/` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/index.html) `ha` | [index](https://homepages.cwi.nl/~aeb/go/games/games/Shusaku/index.html) `#mv` | file text |
| `Honinbo_Hon-1941-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Honinbo/Title/Hon-1941-1.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Honinbo_Hon-1985-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Honinbo/Title/Hon-1985-1.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Honinbo_Hon-2026-5.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Honinbo/Title/Hon-2026-5.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Meijin_Mei-1976-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Meijin/Title/Mei-1976-1.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Meijin_Mei-2026-7.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Meijin/Title/Mei-2026-7.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Kisei_Kis-2026-7.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Kisei/Title/Kis-2026-7.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Judan_Jud-1962-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Judan/Title/Jud-1962-1.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Oza_Oza-1953-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Oza/Title/Oza-1953-1.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Tengen_Ten-1975-1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Tengen/Title/Ten-1975-1.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Gosei_Gos-2026-5.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Gosei/Title/Gos-2026-5.sgf> | folder outside `other_sizes/` | — | — | file text |
| `NHK_01_F.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/NHK/01/F.sgf> | folder outside `other_sizes/` | — | — | file text |
| `NHK_30_F.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/NHK/30/F.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Ing_01_01.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Ing/01/01.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Samsung_01_F1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Samsung/01/F1.sgf> | folder outside `other_sizes/` | — | — | file text |
| `LG_31_F3.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/LG/31/F3.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Chunlan_15_F3.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Chunlan/15/F3.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Fujitsu_01_15.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Fujitsu/01/15.sgf> | folder outside `other_sizes/` | — | — | file text |
| `Ibero_01_15.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/Ibero/01/15.sgf> | folder outside `other_sizes/` | — | — | file text |
| `AlphaGo_FanHui_1.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/AlphaGo/FanHui/1.sgf> | folder outside `other_sizes/` | — | [index](https://homepages.cwi.nl/~aeb/go/games/games/AlphaGo/index.html) `#mv` | file text |
| `AlphaGo_selfplay_2c.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/AlphaGo/selfplay/2c.sgf> | folder outside `other_sizes/` | — | [index](https://homepages.cwi.nl/~aeb/go/games/games/AlphaGo/index.html) `#mv` | file text |
| `AlphaGo_selfplay_3c.sgf` | <https://homepages.cwi.nl/~aeb/go/games/games/AlphaGo/selfplay/3c.sgf> | folder outside `other_sizes/` | — | [index](https://homepages.cwi.nl/~aeb/go/games/games/AlphaGo/index.html) `#mv` | file text |
