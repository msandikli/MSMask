# MSMask

MSMask finds sensitive data in Turkish screenshots and covers it with black boxes.
It runs fully on your own Windows machine: no cloud service, no network calls.

It comes as two programs that share one library:

- **MSMask.Cli**: a command-line tool that masks one image or measures the pipeline on a labeled data set.
- **MSMask.Tray**: a tray app that masks screenshots while you work (Ctrl+Shift+M, the clipboard and the
  Screenshots folder).

## How it works

```
image
  → preprocessing   grayscale, local inversion of dark regions, 2x upscale
  → Tesseract OCR   languages tur+eng, page segmentation mode 11 (sparse text)
  → line builder    groups words into lines by their position only
  → regex rules     with check-digit validation (TCKN check digits, IBAN mod 97, Luhn)
  → Turkish NER     BERT model (akdeniz27/bert-base-turkish-cased-ner) run with ONNX Runtime
  → black boxes     painted over every detection, with a small margin
```

1. **Preprocessing** (`OcrImagePreparer`). The image is turned into grayscale. Every pixel whose
   surroundings (a 49 x 49 px square) are dark is inverted, so light text on a dark panel becomes dark text on
   a light panel. This is done per region, not for the whole image, because one screenshot often has both
   light and dark areas. Then the image is enlarged 2x. Word boxes are scaled back to original coordinates.
2. **OCR** (`TesseractOCREngine`). Tesseract reads the words with `tur+eng` (only `eng` if
   `tur.traineddata` is missing). Mode 11 is used because screenshots have scattered labels, cells and
   buttons, not book pages. Large images can be read in parallel horizontal bands.
3. **Line builder** (`LineBuilder`). Words are joined into lines by their vertical overlap and horizontal
   gap. The line and block numbers from Tesseract are not used, because in mode 11 a label and its value can
   end up in different blocks.
4. **Regex rules** (`MSMask.Core/Rules`, run by `PatternMatcher`). Each rule finds candidates in a line.
   TCKN, IBAN and card numbers must pass their check-digit test (`Validators`). When two candidates
   overlap, the rule with the lower priority number wins. Many rules accept common OCR mistakes (for example
   `@` read as `©`, or spaces inside an e-mail address).
5. **NER** (`BertEntityRecognizer`, `NerDetector`). The Turkish BERT model labels person names (`PER`) and
   locations (`LOC`). Entities with a score below 0.5 are dropped. Organizations are not masked.
6. **Masking** (`ImageMasker`). Every detection is painted black.

The CLI, the tray app and the evaluation all use the same `Pipeline` class, so the measured system is the
system that runs.

## What it masks

| Kind (in reports) | Meaning | Found by |
|---|---|---|
| `TCKN` | Turkish national ID number (11 digits, two check digits) | rule + check digits |
| `TELEFON` | Phone number (Turkish mobile and landline, and international forms) | rule |
| `EPOSTA` | E-mail address | rule |
| `IBAN` | IBAN (ISO 13616 mod-97 check) | rule + check digits |
| `KREDI_KARTI` | Payment card number (Luhn check) | rule + check digits |
| `API_ANAHTARI` | API key, access token, password or connection-string secret (known prefixes and `key=value` forms) | rule |
| `ADRES` | Street address (mahalle, cadde, sokak, bulvar with numbers) or postal code | rule |
| `KISI_ADI` | Person name | NER only |
| `KONUM` | Location (city, district) | NER only |

## Requirements

- Windows 10 or 11 (64-bit). The tray app needs Windows. The core library and CLI target plain `net10.0`, but
  they have only been tested on Windows.
- [.NET 10 SDK](https://dotnet.microsoft.com/download).
- **Tesseract language data.** `tessdata/eng.traineddata` and `tessdata/tur.traineddata` are in this
  repository. The program looks for a folder with `eng.traineddata` in this order:
  1. the folder in the `MSMASK_TESSDATA_DIR` environment variable;
  2. a `tessdata` folder next to the program or in any folder above it (this is how the build output and the
     tests find the one at the repository root);
  3. `Tesseract-OCR\tessdata` in Program Files.
- **NER model** (needed for `--ner` and for the tray app). The model is **not** in the repository (about
  420 MB; `models/` is in `.gitignore`). Put an ONNX export of `akdeniz27/bert-base-turkish-cased-ner` in
  `models/bert-base-turkish-cased-ner/` with these three files:
  - `model.onnx`: the network;
  - `vocab.txt`: the WordPiece vocabulary;
  - `config.json`: must contain the `id2label` section.

  The program looks in the folder in the `MSMASK_NER_MODEL_DIR` environment variable first, then for
  `models/bert-base-turkish-cased-ner` next to the program or in any folder above it.

Example, to use files from another place:

```powershell
$env:MSMASK_TESSDATA_DIR = "D:\ocr\tessdata"
$env:MSMASK_NER_MODEL_DIR = "D:\models\bert-base-turkish-cased-ner"
```

## Build and test

From the repository root:

```powershell
dotnet build -c Release
```

```powershell
dotnet test -c Release
```

All 338 tests pass. Tests that need the Tesseract data or the NER model are skipped (not failed) when those
files are missing, and the skip message says why.

## Command-line tool

Run it with `dotnet run --project MSMask.Cli -c Release -- <command> ...`, or run
`MSMask.Cli\bin\Release\net10.0\MSMask.Cli.exe` directly after a build.

### `mask`: mask one image

```
mask <input> <output> [--engine tesseract] [--no-checksum] [--ner] [--ner-model dir]
```

```powershell
dotnet run --project MSMask.Cli -c Release -- mask screenshot.png screenshot_masked.png --ner
```

It prints the number of detections per kind and the time taken. The output format follows the file
extension: `.png`, `.jpg` / `.jpeg` or `.webp`.

### `eval`: measure on a labeled data set

```
eval <labels.json> [--engine tesseract] [--no-checksum] [--ner] [--ner-model dir] [--all-kinds] [--limit N] [--out prefix]
```

```powershell
dotnet run --project MSMask.Cli -c Release -- eval data\dev\labels.json --ner --out results\dev\tesseract_ner
```

It prints a Markdown table and writes three files: `<prefix>.json`, `<prefix>.md` and
`<prefix>_errors.jsonl` (every missed, wrong or unprotected item; this file is ignored by Git). Without `--out`, the prefix is `results/<data set folder>/<engine>`, plus `_ner` with `--ner`
and `_nochecksum` with `--no-checksum`.

### Options

| Option | Commands | Meaning |
|---|---|---|
| `--engine <name>` | both | OCR engine. Only `tesseract` exists (default). |
| `--ner` | both | Also run the NER model for person names and locations. |
| `--ner-model <dir>` | both | Folder of the NER model, instead of the automatic search. |
| `--no-checksum` | both | Skip the TCKN / IBAN / card check digits. Only for the checksum ablation experiment. |
| `--all-kinds` | `eval` | Also score kinds the pipeline cannot find (for example person names without `--ner`). |
| `--limit <N>` | `eval` | Use only the first N images. |
| `--out <prefix>` | `eval` | Path prefix of the report files. |

Exit codes: `0` success, `1` error (for example a missing file), `2` wrong usage.

### Label file format

```json
{
  "seed": 1,
  "images": [
    { "file": "images/0000.png", "width": 900, "height": 600,
      "labels": [ { "kind": "TCKN", "box": [40, 10, 150, 30], "text": "10000000146" } ] }
  ]
}
```

`file` is relative to the folder of `labels.json`. Boxes are `[x0, y0, x1, y1]` in pixels. Extra fields are
ignored.

## Tray app

```powershell
dotnet run --project MSMask.Tray -c Release
```

The app has no window, only an icon in the notification area. Only one copy can run at a time. Its menu
(in Turkish) has: capture and mask, automatic masking on/off, open the output folder, and exit.

- **Ctrl+Shift+M** (or the first menu item): captures the monitor under the mouse pointer, masks it, copies
  the masked image to the clipboard and saves it as `Pictures\MSMask\MSMask_<date>_<time>.png`. The unmasked
  capture is never written to disk.
- **Automatic masking** (on when the app starts): while the app runs,
  - every image another program puts on the clipboard (PrintScreen, Alt+PrintScreen, Win+Shift+S, Snipping
    Tool and so on) is masked, and the clipboard is replaced with the masked image. If you copy something new
    in the meantime, your new content is kept;
  - every new PNG file in the Windows Screenshots folder (usually `Pictures\Screenshots`, for example from
    Win+PrintScreen) is masked and replaced in place. The unmasked original is not kept.
- The OCR data and the NER model are loaded in the background at start. If they are missing, masking fails
  and the app shows an error notification.

### Known limits

- **Clipboard history and cloud sync.** Windows clipboard history (Win+V) and OneDrive (if it syncs the
  Screenshots folder) can keep the unmasked original, because they copy it before MSMask replaces it. Turn
  them off if this matters.
- **A very quick paste can be unmasked.** Masking takes about 1 to 3 seconds. If you paste within that time,
  you paste the original.
- **Every copied image is masked.** The app cannot tell a screenshot from any other copied image (for
  example a photo copied from a browser), so it masks all of them while automatic masking is on.
- Masking only covers what OCR can read. Very small, blurred or stylized text can be missed.

## Evaluation

The `eval` command compares the detections with the labels in `labels.json`:

- **Match**: a detection and a label match when they have the **same kind** and their **IoU is at least
  0.5**. Pairs are taken greedily, highest IoU first, and each detection and label is used at most once.
  Precision, recall and F1 are counted from these matches, per kind and in total (micro average). Macro F1
  is also reported.
- **Protection**: a label is **protected** when **at least 95% of its pixels** are painted by the masks
  (any kind, margins included). This answers the privacy question directly: an IoU of 0.5 can still leave
  half of a number visible.
- **Latency**: mean, median and p95 time per image, and the mean time of each stage.

Without `--ner`, the person name and location labels are left out of the score (unless `--all-kinds` is
given), so the two rows below are scored on different label sets.

### Results on the development set

`data/dev`: 150 synthetic Turkish screenshots. Full tables: [results/dev/tesseract_ner.md](results/dev/tesseract_ner.md)
and [results/dev/tesseract.md](results/dev/tesseract.md).

| Pipeline | Kinds scored | Precision | Recall | F1 | Protection | Median latency |
|---|---|---:|---:|---:|---:|---:|
| Rules + NER (`tesseract+ner`) | all 9 | 0.962 | 0.948 | 0.955 | 0.941 | 1278 ms |
| Rules only (`tesseract`) | 7 rule kinds | 0.986 | 0.978 | 0.982 | 0.963 | 729 ms |

With NER, the weakest kinds are `KONUM` (F1 0.897), `KISI_ADI` (0.927) and `API_ANAHTARI` (0.940). The
checksum-based kinds are all above 0.98 F1 with no false positives. A later re-run of the same set is in
`results/rerun_20261125/`.

### Results on public benchmark sets

These are public benchmark sets whose texts were rendered to images and converted to the same label format,
to test the system on data it was not tuned on. All runs use rules + NER.

| Data set (test split) | Images | Precision | Recall | F1 | Protection | Report |
|---|---:|---:|---:|---:|---:|---|
| NeonRedact-TR | 300 | 0.751 | 0.893 | 0.816 | 0.892 | [neonredact_test](results/neonredact_test/tesseract_ner.md) |
| WikiANN-tr | 500 | 0.726 | 0.791 | 0.757 | 0.650 | [wikiann_test](results/wikiann_test/tesseract_ner.md) |
| Mishra, first run | 30 | 0.521 | 0.569 | 0.544 | 0.574 | [mishra_test](results/mishra_test/tesseract_ner.md) |
| Mishra, second run (later code) | 30 | 0.572 | 0.699 | 0.629 | 0.704 | [mishra_test v2](results/mishra_test/tesseract_ner_v2.md) |
| WebPII, full label set | 1400 | 0.180 | 0.312 | 0.228 | 0.300 | [webpii_test](results/webpii_test/full_tesseract_ner.md) |

Development splits of NeonRedact-TR and WikiANN-tr are in `results/neonredact_dev/` and `results/wikiann_dev/`.

The data sets themselves (`data/`) are not in the repository; only the result reports are.

## Project layout

```
MSMask.slnx                 solution file
MSMask.Core/                the library: OCR, lines, rules, NER, masking, evaluation
  Ocr/                      Tesseract engine and image preprocessing
  Lines/                    line builder
  Rules/  Patterns/         regex rules and the matcher that resolves overlaps
  Validators.cs             TCKN, IBAN and Luhn check digits
  Ner/                      WordPiece tokenizer, BERT recognizer (ONNX), NER detector
  Masking/                  mask geometry and painting
  Evaluation/               matching, metrics and report writer
  AutoMasking/              helpers for the tray app (clipboard filter, file readiness, queue)
  Pipeline.cs               runs every stage in order
MSMask.Cli/                 command-line tool (mask, eval)
MSMask.Tray/                Windows tray app (hotkey, clipboard, Screenshots folder)
tests/MSMask.Core.Tests/    xUnit tests
tessdata/                   Tesseract language data (eng, tur)
results/                    evaluation reports (.md and .json)
docs/                       developer notes
data/                       data sets (not in Git)
models/                     NER model (not in Git)
```

## Privacy

- Everything runs on your machine. MSMask sends nothing over the network: no telemetry, no cloud OCR, no
  online model.
- The development set is synthetic: names, numbers and addresses were generated, and the ID, IBAN and card
  numbers are made-up values that pass the check-digit tests. The other data sets are public benchmark
  sets. No real personal data was used.
- The tray app never writes an unmasked capture to disk. See [Known limits](#known-limits) for the cases
  where Windows itself can keep a copy.

## More documentation

- [docs/adding-a-rule.md](docs/adding-a-rule.md): how to add a new detection rule.

## Third-party components

| Component | Used for | License |
|---|---|---|
| [Tesseract OCR](https://github.com/tesseract-ocr/tesseract) and its `eng` / `tur` language data | text recognition | Apache-2.0 |
| [TesseractOCR](https://github.com/Sicos1977/TesseractOCR) (NuGet wrapper) | calling Tesseract from .NET | Apache-2.0 |
| [ONNX Runtime](https://github.com/microsoft/onnxruntime) | running the BERT model | MIT |
| [SkiaSharp](https://github.com/mono/SkiaSharp) | image decoding, encoding and drawing | MIT |
| [akdeniz27/bert-base-turkish-cased-ner](https://huggingface.co/akdeniz27/bert-base-turkish-cased-ner), based on [dbmdz/bert-base-turkish-cased](https://huggingface.co/dbmdz/bert-base-turkish-cased) | Turkish NER model (not shipped in this repository) | see the model card |
| [xUnit](https://xunit.net/), [coverlet](https://github.com/coverlet-coverage/coverlet) | tests only | Apache-2.0, MIT |

## License

No license has been chosen for MSMask itself yet.
