import sys
import os
import json
import re
from PIL import Image, ImageOps
from rapidocr_onnxruntime import RapidOCR

engine = RapidOCR()

def normalize_urdu_digits(text):
    if not text:
        return ""
    urdu_digits = "۰۱۲۳۴۵۶۷۸۹٠١٢٣٤٥٦٧٨٩"
    western_digits = "01234567890123456789"
    return text.translate(str.maketrans(urdu_digits, western_digits))

def parse_date(text):
    if not text:
        return None
    text = normalize_urdu_digits(text)
    m = re.search(r'\b(\d{1,2})[\s\-\/\.](\d{1,2})[\s\-\/\.](\d{2,4})\b', text)
    if m:
        d, mo, yr = int(m.group(1)), int(m.group(2)), int(m.group(3))
        if yr < 100: yr += 2000
        if 1 <= mo <= 12 and 1 <= d <= 31:
            return f"{yr:04d}-{mo:02d}-{d:02d}"
        elif 1 <= d <= 12 and 1 <= mo <= 31:
            return f"{yr:04d}-{d:02d}-{mo:02d}"
    return None

def clean_number(text):
    if not text:
        return 0.0
    text = normalize_urdu_digits(text)
    clean = re.sub(r'[\/=\=\-RsPKR\s,kcg\%~|:;]', '', text)
    m = re.search(r'\d+(?:\.\d+)?', clean)
    return float(m.group()) if m else 0.0

def dynamic_extract(image_path):
    raw_img = Image.open(image_path)
    img = ImageOps.exif_transpose(raw_img)
    w, h = img.size

    results, _ = engine(image_path)
    ocr_tokens = []
    if results:
        for bbox, text, conf in results:
            x_min = int(min(p[0] for p in bbox))
            y_min = int(min(p[1] for p in bbox))
            x_max = int(max(p[0] for p in bbox))
            y_max = int(max(p[1] for p in bbox))
            ocr_tokens.append({
                "text": text.strip(),
                "x": x_min,
                "y": y_min,
                "w": x_max - x_min,
                "h": y_max - y_min,
                "cx": (x_min + x_max) / 2.0,
                "cy": (y_min + y_max) / 2.0,
                "conf": float(conf)
            })

    result = {
        "bill_number": "",
        "bill_date": "",
        "raw_supplier_name": "",
        "grand_total": 0.0,
        "items": []
    }

    if not ocr_tokens:
        return result

    # 1. Header extraction
    top_tokens = [t for t in ocr_tokens if t["cy"] < h * 0.35]
    for t in sorted(top_tokens, key=lambda x: (x["y"], x["x"])):
        txt = t["text"].strip()
        d = parse_date(txt)
        if d and not result["bill_date"]:
            result["bill_date"] = d
            continue
        
        # Look for Invoice / Bill No
        nm = re.search(r'(?:No|Inv|Bill|نمبر|بل)[\s\:\.\#\-]*([A-Za-z0-9\-\/]+)', txt, re.IGNORECASE)
        if nm and not result["bill_number"]:
            result["bill_number"] = nm.group(1)
        elif not result["bill_number"] and re.match(r'^[A-Za-z0-9]{3,8}$', txt) and t["y"] < h * 0.25:
            if not any(w in txt.lower() for w in ["date", "bill", "from", "terms", "order", "invoice"]):
                result["bill_number"] = txt

        if not any(k in txt.lower() for k in ["date", "inv", "order", "terms", "quantity", "description", "price", "total", "تعداد", "تفصیل", "نرخ", "روپے"]):
            if len(txt) > 2 and t["y"] < h * 0.28 and not result["raw_supplier_name"]:
                result["raw_supplier_name"] = txt

    if not result["bill_number"]:
        # Search anywhere in top tokens for numbers like 354, 3892
        for t in top_tokens:
            m = re.search(r'\b(\d{3,7})\b', t["text"])
            if m:
                result["bill_number"] = m.group(1)
                break

    if not result["bill_date"]:
        for t in ocr_tokens:
            d = parse_date(t["text"])
            if d:
                result["bill_date"] = d
                break

    if not result["raw_supplier_name"]:
        result["raw_supplier_name"] = "Scanned Supplier"

    # 2. Table Layout & Column Alignment
    header_y = 0
    col_layout = "EN"
    for t in ocr_tokens:
        txt = t["text"].lower()
        if any(w in txt for w in ["quantity", "description", "unit price", "rate", "particulars"]):
            col_layout = "EN"
            if t["cy"] > header_y and t["cy"] < h * 0.5:
                header_y = max(header_y, t["cy"])
        elif any(w in txt for w in ["تعداد", "تفصیل", "نرخ", "روپے"]):
            col_layout = "UR"
            if t["cy"] > header_y and t["cy"] < h * 0.5:
                header_y = max(header_y, t["cy"])

    table_top = (header_y + 10) if header_y > 0 else (h * 0.30)
    
    # Detect bottom total line
    total_y = h * 0.96
    detected_grand_total = 0.0
    for t in ocr_tokens:
        txt = t["text"].lower()
        if t["cy"] > h * 0.65:
            if any(w in txt for w in ["total", "ٹوٹل", "net", "grand"]):
                total_y = min(total_y, t["cy"])
            val = clean_number(t["text"])
            if val > 0 and t["cy"] > h * 0.80:
                if val > detected_grand_total:
                    detected_grand_total = val

    table_bottom = total_y - 5 if total_y < h else h * 0.90

    # 3. Dynamic Row Clustering
    table_tokens = [t for t in ocr_tokens if table_top <= t["cy"] <= table_bottom]
    table_tokens.sort(key=lambda t: t["cy"])

    clusters = []
    row_thresh = max(18.0, h * 0.038)

    for t in table_tokens:
        placed = False
        for c in clusters:
            avg_cy = sum(item["cy"] for item in c) / len(c)
            if abs(t["cy"] - avg_cy) <= row_thresh:
                c.append(t)
                placed = True
                break
        if not placed:
            clusters.append([t])

    # 4. Extract Line Items
    line_no = 1
    items = []

    for cluster in clusters:
        cluster.sort(key=lambda t: t["cx"])
        min_y = min(t["y"] for t in cluster)
        max_y = max(t["y"] + t["h"] for t in cluster)
        row_h = max_y - min_y

        qty = 0.0
        rate = 0.0
        amount = 0.0
        desc_tokens = []

        if col_layout == "EN":
            # Left to right: Qty (0-28%), Desc (28-70%), Rate (70-85%), Total (85-100%)
            for t in cluster:
                x_rel = t["cx"] / float(w)
                val = clean_number(t["text"])
                if x_rel <= 0.28 and val > 0 and qty == 0 and val <= 1000:
                    qty = val
                elif x_rel >= 0.72 and val > 0 and amount == 0:
                    amount = val
                elif 0.50 <= x_rel < 0.72 and val > 0 and rate == 0:
                    rate = val
                else:
                    desc_tokens.append(t["text"])
        else:
            # Right to left (Urdu): Total (0-28%), Rate (28-48%), Desc (48-75%), Qty (75-100%)
            for t in cluster:
                x_rel = t["cx"] / float(w)
                val = clean_number(t["text"])
                if x_rel <= 0.28 and val > 0 and amount == 0:
                    amount = val
                elif 0.28 < x_rel <= 0.48 and val > 0 and rate == 0:
                    rate = val
                elif x_rel >= 0.72 and val > 0 and qty == 0 and val <= 1000:
                    qty = val
                else:
                    desc_tokens.append(t["text"])

        desc_text = " ".join(desc_tokens).strip()
        desc_text = re.sub(r'[\/=\-\|\:\;]+$', '', desc_text).strip()

        if qty == 0:
            qty = 1.0

        if qty > 0 and rate > 0 and amount == 0:
            amount = qty * rate
        elif qty > 0 and amount > 0 and rate == 0:
            rate = amount / qty
        elif amount == 0 and rate > 0:
            amount = qty * rate

        if desc_text or amount > 0 or rate > 0:
            items.append({
                "line_number": line_no,
                "description": desc_text if desc_text else f"Product {line_no}",
                "quantity": qty,
                "rate": rate,
                "amount": amount,
                "box": [0, max(0, min_y - 2), w, max(24, row_h + 4)]
            })
            line_no += 1

    result["items"] = items
    calc_tot = sum(it["amount"] for it in items)
    result["grand_total"] = calc_tot if calc_tot > 0 else detected_grand_total
    return result

if __name__ == "__main__":
    test_path = sys.argv[1] if len(sys.argv) > 1 else r"C:\Users\QS\.gemini\antigravity-ide\brain\a9039e57-e88c-40eb-b2cc-c2d1a9dc3995\.user_uploaded\media_1788369727287.jpg"
    res = dynamic_extract(test_path)
    print(json.dumps(res, indent=2, ensure_ascii=False))
