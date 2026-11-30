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
from vector_store import add_document_chunks, load_or_create_index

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


class AskRequest(BaseModel):
    question: str
    department: Optional[str] = "ALL"
    top_k: Optional[int] = 4


class TextTagRequest(BaseModel):
    title: str
    description: Optional[str] = ""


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
    return predict_tags(combined_text)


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

    if department.strip():
        final_depts = [d.strip().upper() for d in department.split(",") if d.strip()]
    else:
        final_depts = predictions["departments"]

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
        "predicted_department": predictions["department"],
        "predicted_departments": predictions["departments"],
        "department_confidence": predictions["department_confidence"],
        "department_scores": predictions["department_scores"],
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

    dept_filter = None if not payload.department or payload.department.upper() == "ALL" else payload.department
    result = generate_rag_answer(
        user_question=payload.question,
        department_filter=dept_filter,
        top_k=payload.top_k or 4,
    )
    return result