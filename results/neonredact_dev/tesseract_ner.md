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
| ADRES | 19 | 7 | 3 | 0.731 | 0.864 | 0.792 | 0.909 (20/22) |
| KISI_ADI | 114 | 5 | 10 | 0.958 | 0.919 | 0.938 | 0.871 (108/124) |
| KONUM | 0 | 54 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| **Total (micro)** | 227 | 84 | 13 | **0.730** | **0.946** | **0.824** | **0.925** |

Macro F1: 0.714 · Latency (ms): mean 1327, median 569, p95 4995 · Stage means: lines 0, ner 471, ocr 850, patterns 6
