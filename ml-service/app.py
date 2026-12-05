import os
import shutil
import sys
from typing import Optional
from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from fastapi.middleware.cors import CORSMiddleware
from pydantic import BaseModel

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
SRC_DIR = os.path.join(BASE_DIR, "src")
UPLOADS_DIR = os.path.join(BASE_DIR, "data", "uploads")

if SRC_DIR not in sys.path:
    sys.path.append(SRC_DIR)

from chunker import chunk_text
from classifier import predict_tags
from rag_engine import generate_rag_answer
from text_extractor import extract_text_from_file
from vector_store import add_document_chunks, load_or_create_index, search_similar_chunks

app = FastAPI(
    title="Campus Bazaar AI & ML Microservice",
    description="Auto-tagging and RAG Academic Assistant for UET Institute of Data Science",
    version="1.0.0",
)

app.add_middleware(
    CORSMiddleware,
    allow_origins=["*"],
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

ALLOWED_EXTENSIONS = {".pdf", ".docx", ".pptx", ".txt"}


def normalize_dept_code(code: str) -> str:
    clean = code.strip().upper()
    return "APC" if clean == "APC" else clean


class AskRequest(BaseModel):
    question: str
    department: Optional[str] = "ALL"
    top_k: Optional[int] = 4


class TextTagRequest(BaseModel):
    title: str
    description: Optional[str] = ""


class DuplicateCheckRequest(BaseModel):
    text: Optional[str] = ""
    filename: Optional[str] = ""
    threshold: Optional[float] = 0.88


@app.get("/")
def health_check():
    index, metadata = load_or_create_index()
    return {
        "status": "online",
        "service": "Campus Bazaar ML & RAG API",
        "indexed_chunks": index.ntotal,
        "indexed_records": len(metadata),
    }


@app.post("/predict-tags-text")
def predict_tags_from_text(payload: TextTagRequest):
    combined_text = f"{payload.title} {payload.description}".strip()
    if not combined_text:
        raise HTTPException(status_code=400, detail="Title or description is required.")
    res = predict_tags(combined_text)
    res["department"] = normalize_dept_code(res["department"])
    res["departments"] = [normalize_dept_code(d) for d in res["departments"]]
    if "APC" in res.get("department_scores", {}):
        res["department_scores"]["APC"] = res["department_scores"].pop("APC")
    return res


@app.post("/check-duplicate")
def check_semantic_duplicate(payload: DuplicateCheckRequest):
    query_text = (payload.text or payload.filename or "").strip()
    if not query_text:
        raise HTTPException(status_code=400, detail="Text or filename is required for duplicate check.")

    matches = search_similar_chunks(query=query_text[:1000], top_k=1)
    if matches and matches[0]["score"] >= (payload.threshold or 0.88):
        top = matches[0]
        return {
            "is_duplicate": True,
            "similarity_score": top["score"],
            "matched_filename": top["filename"],
            "matched_department": normalize_dept_code(top["department"]),
        }

    return {
        "is_duplicate": False,
        "similarity_score": matches[0]["score"] if matches else 0.0,
        "matched_filename": None,
        "matched_department": None,
    }


@app.post("/analyze-upload")
async def analyze_and_index_upload(
    file: UploadFile = File(...),
    title: Optional[str] = Form(""),
    department: Optional[str] = Form(""),
    category: Optional[str] = Form(""),
):
    ext = os.path.splitext(file.filename)[1].lower()
    if ext not in ALLOWED_EXTENSIONS:
        raise HTTPException(
            status_code=400,
            detail=f"Unsupported file type '{ext}'. Allowed: .pdf, .docx, .pptx, .txt",
        )

    os.makedirs(UPLOADS_DIR, exist_ok=True)
    saved_path = os.path.join(UPLOADS_DIR, file.filename)

    with open(saved_path, "wb") as buffer:
        shutil.copyfileobj(file.file, buffer)

    extracted_text = extract_text_from_file(saved_path)
    if not extracted_text:
        raise HTTPException(status_code=400, detail="Could not extract readable text from file.")

    classification_input = f"{title} {file.filename} {extracted_text[:2000]}".strip()
    predictions = predict_tags(classification_input)

    pred_dept = normalize_dept_code(predictions["department"])
    pred_depts = [normalize_dept_code(d) for d in predictions["departments"]]
    dept_scores = dict(predictions["department_scores"])
    if "APC" in dept_scores:
        dept_scores["APC"] = dept_scores.pop("APC")

    if department.strip():
        final_depts = [normalize_dept_code(d) for d in department.split(",") if d.strip()]
    else:
        final_depts = pred_depts

    final_cat = category.strip() if category.strip() else predictions["category"]

    chunks = chunk_text(extracted_text, chunk_size=500, overlap=100)
    chunks_added = add_document_chunks(
        chunks=chunks,
        filename=file.filename,
        departments=final_depts,
        category=final_cat,
    )

    return {
        "filename": file.filename,
        "predicted_department": pred_dept,
        "predicted_departments": pred_depts,
        "department_confidence": predictions["department_confidence"],
        "department_scores": dept_scores,
        "predicted_category": predictions["category"],
        "category_confidence": predictions["category_confidence"],
        "assigned_departments": final_depts,
        "assigned_category": final_cat,
        "chunks_indexed": chunks_added,
    }


@app.post("/ask-ai")
def ask_ai_assistant(payload: AskRequest):
    if not payload.question.strip():
        raise HTTPException(status_code=400, detail="Question cannot be empty.")

    dept_filter = (
        None
        if not payload.department or payload.department.upper() == "ALL"
        else normalize_dept_code(payload.department)
    )
    result = generate_rag_answer(
        user_question=payload.question,
        department_filter=dept_filter,
        top_k=payload.top_k or 4,
    )
    return result