import os
import shutil
import sys
from typing import Optional
from fastapi import FastAPI, File, Form, HTTPException, UploadFile
from fastapi.middleware.cors import CORSMiddleware
from groq import Groq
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
    description="Auto-tagging and Hybrid RAG + LLM Academic Assistant for UET Institute of Data Science",
    version="1.1.0",
)

ALLOWED_ORIGINS = [
    "http://localhost:5500",
    "http://127.0.0.1:5500",
    "http://localhost:5501",
    "http://127.0.0.1:5501",
    "http://localhost:5195",
    "https://localhost:7195",
]

app.add_middleware(
    CORSMiddleware,
    allow_origins=ALLOWED_ORIGINS,
    allow_credentials=True,
    allow_methods=["*"],
    allow_headers=["*"],
)

ALLOWED_EXTENSIONS = {".pdf", ".docx", ".pptx", ".txt"}
HYBRID_SIMILARITY_THRESHOLD = 0.42
LLM_MODEL = "openai/gpt-oss-120b"


def normalize_dept_code(code: str) -> str:
    clean = code.strip().upper()
    return "APC" if clean == "APC" else clean


def generate_general_llm_answer(user_question: str, dept_filter: Optional[str]) -> dict:
    api_key = os.getenv("GROQ_API_KEY", "").strip()
    if not api_key:
        return {
            "answer": "GROQ_API_KEY is not configured on the ML service. Please set it in your environment to enable general LLM answers.",
            "sources": [],
            "mode": "General LLM (Missing Key)",
        }

    dept_context = f" Focus especially on the {dept_filter} discipline where relevant." if dept_filter else ""
    system_prompt = (
        "You are Campus Bazaar's academic study assistant for university students at UET's Institute of Data Science "
        "(covering Data Science, Software Engineering, Business Data Analytics, and Applied Computing)."
        f"{dept_context} Provide clear, accurate, well-structured explanations, code examples, or practice MCQs."
    )

    client = Groq(api_key=api_key)
    completion = client.chat.completions.create(
        model=LLM_MODEL,
        messages=[
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_question},
        ],
        temperature=0.4,
    )

    answer_text = completion.choices[0].message.content or "No response generated."
    return {
        "answer": answer_text,
        "sources": [],
        "mode": "General LLM",
    }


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
        "service": "Campus Bazaar Hybrid ML & RAG API",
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



class ModerationRequest(BaseModel):
    text: str


@app.post("/moderate")
@app.post("/api/moderate")
def moderate_text(payload: ModerationRequest):
    clean_text = (payload.text or "").strip()
    if not clean_text:
        raise HTTPException(status_code=400, detail="Text is required for moderation.")

    lowered = clean_text.lower()
    spam_terms = ["free money", "click here", "buy now", "crypto signal", "guaranteed profit", "whatsapp me", "dm for"]
    abusive_terms = ["idiot", "stupid", "dumb", "shut up", "trash", "scam", "cheat"]

    matched_spam = [t for t in spam_terms if t in lowered]
    matched_abuse = [t for t in abusive_terms if t in lowered]

    is_spam = len(matched_spam) > 0
    is_inappropriate = len(matched_abuse) > 0
    flagged = is_spam or is_inappropriate

    label = "Spam" if is_spam else ("Inappropriate" if is_inappropriate else "Clean")
    confidence = 0.88 if flagged else 0.95
    reasons = matched_spam + matched_abuse

    return {
        "isAppropriate": not flagged,
        "flagReason": f"Matched terms: {', '.join(reasons)}" if flagged else None,
        "confidence": confidence,
        "isSpam": is_spam,
        "classificationLabel": label,
    }

@app.post("/ask-ai")
@app.post("/ask")
def ask_ai_assistant(payload: AskRequest):
    question = payload.question.strip()
    if not question:
        raise HTTPException(status_code=400, detail="Question cannot be empty.")

    dept_filter = (
        None
        if not payload.department or payload.department.upper() == "ALL"
        else normalize_dept_code(payload.department)
    )

    matches = search_similar_chunks(query=question, top_k=payload.top_k or 4)
    has_strong_doc_match = len(matches) > 0 and matches[0].get("score", 0.0) >= HYBRID_SIMILARITY_THRESHOLD

    if has_strong_doc_match:
        result = generate_rag_answer(
            user_question=question,
            department_filter=dept_filter,
            top_k=payload.top_k or 4,
        )
        if isinstance(result, dict):
            result["mode"] = "Document RAG"
        return result

    return generate_general_llm_answer(user_question=question, dept_filter=dept_filter)
