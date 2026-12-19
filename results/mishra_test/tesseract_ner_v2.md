### tesseract+ner

Dataset: `data\mishra_test\labels.json` (30 images), IoU >= 0.5, protection threshold 95%

| Kind | TP | FP | FN | Precision | Recall | F1 | Protection |
|---|---:|---:|---:|---:|---:|---:|---:|
| TCKN | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| TELEFON | 26 | 0 | 2 | 1.000 | 0.929 | 0.963 | 0.929 (26/28) |
| EPOSTA | 23 | 0 | 0 | 1.000 | 1.000 | 1.000 | 1.000 (23/23) |
| IBAN | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| KREDI_KARTI | 26 | 0 | 1 | 1.000 | 0.963 | 0.981 | 0.963 (26/27) |
| API_ANAHTARI | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| ADRES | 0 | 0 | 62 | 0.000 | 0.000 | 0.000 | 0.016 (1/62) |
| KISI_ADI | 76 | 92 | 0 | 0.452 | 1.000 | 0.623 | 1.000 (76/76) |
| KONUM | 0 | 21 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| **Total (micro)** | 151 | 113 | 65 | **0.572** | **0.699** | **0.629** | **0.704** |

Macro F1: 0.396 · Latency (ms): mean 2163, median 1265, p95 8808 · Stage means: lines 2, ner 754, ocr 1393, patterns 14
