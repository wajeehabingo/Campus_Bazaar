import os
import docx
from pypdf import PdfReader
from pptx import Presentation


def extract_text_from_file(file_path):
    if not os.path.exists(file_path):
        raise FileNotFoundError(f"File not found: {file_path}")

    ext = os.path.splitext(file_path)[1].lower()
    extracted_parts = []

    if ext == ".pdf":
        reader = PdfReader(file_path)
        for page in reader.pages:
            page_text = page.extract_text()
            if page_text:
                extracted_parts.append(page_text.strip())

    elif ext == ".docx":
        doc = docx.Document(file_path)
        for para in doc.paragraphs:
            if para.text.strip():
                extracted_parts.append(para.text.strip())

    elif ext == ".pptx":
        prs = Presentation(file_path)
        for slide in prs.slides:
            for shape in slide.shapes:
                if hasattr(shape, "text") and shape.text.strip():
                    extracted_parts.append(shape.text.strip())

    elif ext == ".txt":
        with open(file_path, mode="r", encoding="utf-8", errors="ignore") as f:
            extracted_parts.append(f.read().strip())

    else:
        raise ValueError(f"Unsupported file format: {ext}. Allowed: .pdf, .docx, .pptx, .txt")

    return "\n".join(extracted_parts).strip()