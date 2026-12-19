### tesseract+ner

Dataset: `data\wikiann_dev\labels.json` (50 images), IoU >= 0.5, protection threshold 95%

| Kind | TP | FP | FN | Precision | Recall | F1 | Protection |
|---|---:|---:|---:|---:|---:|---:|---:|
| TCKN | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| TELEFON | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| EPOSTA | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| IBAN | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| KREDI_KARTI | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| API_ANAHTARI | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| ADRES | 0 | 0 | 0 | 0.000 | 0.000 | 0.000 | 0.000 (0/0) |
| KISI_ADI | 403 | 122 | 47 | 0.768 | 0.896 | 0.827 | 0.751 (338/450) |
| KONUM | 350 | 137 | 119 | 0.719 | 0.746 | 0.732 | 0.525 (246/469) |
| **Total (micro)** | 753 | 259 | 166 | **0.744** | **0.819** | **0.780** | **0.635** |

Macro F1: 0.173 · Latency (ms): mean 1872, median 1830, p95 2405 · Stage means: lines 1, ner 620, ocr 1244, patterns 8
