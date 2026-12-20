### tesseract

Dataset: `data/dev/labels.json` (150 images), IoU >= 0.5, protection threshold 95%

| Kind | TP | FP | FN | Precision | Recall | F1 | Protection |
|---|---:|---:|---:|---:|---:|---:|---:|
| TCKN | 124 | 0 | 4 | 1.000 | 0.969 | 0.984 | 0.969 (124/128) |
| TELEFON | 199 | 0 | 2 | 1.000 | 0.990 | 0.995 | 0.990 (199/201) |
| EPOSTA | 227 | 0 | 2 | 1.000 | 0.991 | 0.996 | 0.974 (223/229) |
| IBAN | 147 | 0 | 3 | 1.000 | 0.980 | 0.990 | 0.980 (147/150) |
| KREDI_KARTI | 149 | 0 | 2 | 1.000 | 0.987 | 0.993 | 0.987 (149/151) |
| API_ANAHTARI | 197 | 15 | 10 | 0.929 | 0.952 | 0.940 | 0.894 (185/207) |
| ADRES | 26 | 0 | 1 | 1.000 | 0.963 | 0.981 | 0.963 (26/27) |
| **Total (micro)** | 1069 | 15 | 24 | **0.986** | **0.978** | **0.982** | **0.963** |

Macro F1: 0.983 · Latency (ms): mean 761, median 729, p95 1223 · Stage means: lines 0, ocr 756, patterns 4
