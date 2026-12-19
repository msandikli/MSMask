### tesseract+ner

Dataset: `data\neonredact_dev\labels.json` (100 images), IoU >= 0.5, protection threshold 95%

| Kind | TP | FP | FN | Precision | Recall | F1 | Protection |
|---|---:|---:|---:|---:|---:|---:|---:|
| TCKN | 22 | 1 | 0 | 0.957 | 1.000 | 0.978 | 1.000 (22/22) |
| TELEFON | 28 | 2 | 0 | 0.933 | 1.000 | 0.966 | 1.000 (28/28) |
| EPOSTA | 22 | 7 | 0 | 0.759 | 1.000 | 0.863 | 1.000 (22/22) |
| IBAN | 10 | 0 | 0 | 1.000 | 1.000 | 1.000 | 1.000 (10/10) |
| KREDI_KARTI | 12 | 3 | 0 | 0.800 | 1.000 | 0.889 | 1.000 (12/12) |
| API_ANAHTARI | 0 | 5 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| ADRES | 14 | 11 | 8 | 0.560 | 0.636 | 0.596 | 0.682 (15/22) |
| KISI_ADI | 113 | 5 | 11 | 0.958 | 0.911 | 0.934 | 0.871 (108/124) |
| KONUM | 0 | 56 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| **Total (micro)** | 221 | 90 | 19 | **0.711** | **0.921** | **0.802** | **0.904** |

Macro F1: 0.692 · Latency (ms): mean 496, median 439, p95 1070 · Stage means: lines 0, ner 136, ocr 356, patterns 4
