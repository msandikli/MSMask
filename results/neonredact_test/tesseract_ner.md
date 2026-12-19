### tesseract+ner

Dataset: `data\neonredact_test\labels.json` (300 images), IoU >= 0.5, protection threshold 95%

| Kind | TP | FP | FN | Precision | Recall | F1 | Protection |
|---|---:|---:|---:|---:|---:|---:|---:|
| TCKN | 65 | 0 | 0 | 1.000 | 1.000 | 1.000 | 1.000 (65/65) |
| TELEFON | 75 | 3 | 2 | 0.962 | 0.974 | 0.968 | 0.974 (75/77) |
| EPOSTA | 66 | 9 | 1 | 0.880 | 0.985 | 0.930 | 0.955 (64/67) |
| IBAN | 42 | 0 | 0 | 1.000 | 1.000 | 1.000 | 1.000 (42/42) |
| KREDI_KARTI | 38 | 1 | 0 | 0.974 | 1.000 | 0.987 | 1.000 (38/38) |
| API_ANAHTARI | 0 | 7 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| ADRES | 46 | 31 | 30 | 0.597 | 0.605 | 0.601 | 0.645 (49/76) |
| KISI_ADI | 344 | 18 | 48 | 0.950 | 0.878 | 0.912 | 0.872 (342/392) |
| KONUM | 0 | 155 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| **Total (micro)** | 676 | 224 | 81 | **0.751** | **0.893** | **0.816** | **0.892** |

Macro F1: 0.711 · Latency (ms): mean 456, median 420, p95 842 · Stage means: lines 0, ner 126, ocr 328, patterns 2
