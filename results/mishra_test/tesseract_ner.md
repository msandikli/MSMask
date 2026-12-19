### tesseract+ner

Dataset: `data\mishra_test\labels.json` (30 images), IoU >= 0.5, protection threshold 95%

| Kind | TP | FP | FN | Precision | Recall | F1 | Protection |
|---|---:|---:|---:|---:|---:|---:|---:|
| TCKN | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| TELEFON | 0 | 0 | 28 | 0.000 | 0.000 | 0.000 | 0.000 (0/28) |
| EPOSTA | 23 | 0 | 0 | 1.000 | 1.000 | 1.000 | 1.000 (23/23) |
| IBAN | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| KREDI_KARTI | 24 | 0 | 3 | 1.000 | 0.889 | 0.941 | 0.889 (24/27) |
| API_ANAHTARI | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| ADRES | 0 | 0 | 62 | 0.000 | 0.000 | 0.000 | 0.016 (1/62) |
| KISI_ADI | 76 | 92 | 0 | 0.452 | 1.000 | 0.623 | 1.000 (76/76) |
| KONUM | 0 | 21 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| **Total (micro)** | 123 | 113 | 93 | **0.521** | **0.569** | **0.544** | **0.574** |

Macro F1: 0.285 · Latency (ms): mean 1836, median 1103, p95 6230 · Stage means: lines 2, ner 704, ocr 1117, patterns 13
