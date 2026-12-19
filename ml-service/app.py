import logging
import os
import secrets
import tempfile
import sys
from typing import Optional
from fastapi import Depends, FastAPI, File, Form, Header, HTTPException, UploadFile
from fastapi.middleware.cors import CORSMiddleware
from groq import Groq
from pydantic import BaseModel, Field

logger = logging.getLogger(__name__)

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
SRC_DIR = os.path.join(BASE_DIR, "src")
UPLOADS_DIR = os.path.join(BASE_DIR, "data", "uploads")

if SRC_DIR not in sys.path:
    sys.path.append(SRC_DIR)

from chunker import chunk_text
from classifier import predict_tags
from rag_engine import generate_rag_answer
from text_extractor import extract_text_from_file
from vector_store import (
    VectorStoreIntegrityError,
    add_document_chunks,
    load_or_create_index,
    search_similar_chunks,
)

app = FastAPI(
    title="Campus Bazaar AI & ML Microservice",
    description="Auto-tagging and Hybrid RAG + LLM Academic Assistant for UET Institute of Data Science",
    version="1.1.0",
)

ALLOWED_ORIGINS = [
    origin.strip()
    for origin in os.getenv(
        "ML_ALLOWED_ORIGINS",
        "http://localhost:5500,http://127.0.0.1:5500,http://localhost:5501,http://127.0.0.1:5501,http://localhost:5195,https://localhost:7195",
    ).split(",")
    if origin.strip()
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
LLM_MODEL = os.getenv("GROQ_MODEL", "openai/gpt-oss-120b").strip()


def normalize_dept_code(code: str) -> str:
    clean = code.strip().upper()
    return "APC" if clean in {"AC", "ACP", "APC"} else clean


def verify_internal_key(x_internal_api_key: Optional[str] = Header(default=None)):
    expected_key = os.getenv("ML_INTERNAL_KEY", "").strip()
    if not expected_key:
        return
    if not x_internal_api_key or not secrets.compare_digest(x_internal_api_key.strip(), expected_key):
        raise HTTPException(status_code=401, detail="Invalid or missing ML service API key.")


def generate_general_llm_answer(user_question: str, dept_filter: Optional[str]) -> dict:
    api_key = os.getenv("GROQ_API_KEY", "").strip()
    if not api_key:
        raise HTTPException(
            status_code=503,
            detail="The AI answer provider is not configured. Set GROQ_API_KEY on the ML service.",
        )

    dept_context = f" Focus especially on the {dept_filter} discipline where relevant." if dept_filter else ""
    system_prompt = (
        "You are StudyBot, a general-purpose university study assistant for students at UET's Institute of Data Science, "
        "covering Data Science, Software Engineering, Business Data Analytics, Applied Computing, mathematics, programming, "
        "statistics, databases, networking, algorithms, and other academic subjects. "
        f"{dept_context} Answer any legitimate academic question using your general academic knowledge, even when no uploaded note covers it. "
        "Explain concepts step by step when useful, define technical terms, give worked examples and concise code where appropriate, "
        "and identify assumptions. Do not claim that an answer came from uploaded notes unless note excerpts were actually provided. "
        "For current UET/IDS schedules, rules, contacts, grades, or other institution-specific facts not supplied in the conversation, "
        "state that you cannot verify them and direct the student to official notices. Never invent citations, course policies, or facts."
    )

    client = Groq(api_key=api_key, timeout=20.0)
    completion = client.chat.completions.create(
        model=LLM_MODEL,
        messages=[
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_question},
        ],
        temperature=0.4,
        max_tokens=2000,
    )

    answer_text = (completion.choices[0].message.content or "").strip()
    if not answer_text:
        raise HTTPException(status_code=502, detail="The AI answer provider returned an empty response.")
    return {
        "answer": answer_text,
        "sources": [],
        "mode": "General LLM",
    }


class AskRequest(BaseModel):
    question: str = Field(min_length=1, max_length=5000)
    department: Optional[str] = "ALL"
    top_k: Optional[int] = Field(default=4, ge=1, le=20)


class TextTagRequest(BaseModel):
    title: str = Field(min_length=1, max_length=500)
    description: Optional[str] = Field(default="", max_length=5000)


class DuplicateCheckRequest(BaseModel):
    text: Optional[str] = Field(default="", max_length=1000)
    filename: Optional[str] = Field(default="", max_length=255)
    threshold: Optional[float] = Field(default=0.88, ge=0.0, le=1.0)


@app.get("/")
def health_check():
    try:
        index, metadata = load_or_create_index()
    except VectorStoreIntegrityError as error:
        logger.error("Vector index integrity check failed: %s", error)
        raise HTTPException(
            status_code=503,
            detail="The AI document index is inconsistent. Preserve its files and rebuild it from trusted source documents.",
        ) from error
    return {
        "status": "online",
        "service": "Campus Bazaar Hybrid ML & RAG API",
        "indexed_chunks": index.ntotal,
        "indexed_records": len(metadata),
    }


@app.post("/predict-tags-text", dependencies=[Depends(verify_internal_key)])
def predict_tags_from_text(payload: TextTagRequest):
    combined_text = f"{payload.title} {payload.description}".strip()
    if not combined_text:
        raise HTTPException(status_code=400, detail="Title or description is required.")
    res = predict_tags(combined_text)
    res["department"] = normalize_dept_code(res["department"])
    res["departments"] = [normalize_dept_code(d) for d in res["departments"]]
    scores = dict(res.get("department_scores", {}))
    for alias in ("AC", "ACP"):
        if alias in scores:
            scores["APC"] = max(scores.get("APC", 0.0), scores.pop(alias))
    res["department_scores"] = scores
    return res


@app.post("/check-duplicate", dependencies=[Depends(verify_internal_key)])
def check_semantic_duplicate(payload: DuplicateCheckRequest):
    query_text = (payload.text or payload.filename or "").strip()
    if not query_text:
        raise HTTPException(status_code=400, detail="Text or filename is required for duplicate check.")

    try:
        matches = search_similar_chunks(query=query_text[:1000], top_k=1)
    except VectorStoreIntegrityError as error:
        logger.error("Semantic duplicate check blocked by inconsistent vector index: %s", error)
        raise HTTPException(status_code=503, detail="The AI document index is inconsistent and unavailable.") from error
    if matches and matches[0]["score"] >= payload.threshold:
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


@app.post("/analyze-upload", dependencies=[Depends(verify_internal_key)])
async def analyze_and_index_upload(
    file: UploadFile = File(...),
    title: Optional[str] = Form(""),
    department: Optional[str] = Form(""),
    category: Optional[str] = Form(""),
):
    ext = os.path.splitext(file.filename or "")[1].lower()
    if ext not in ALLOWED_EXTENSIONS:
        raise HTTPException(
            status_code=400,
            detail=f"Unsupported file type '{ext}'. Allowed: .pdf, .docx, .pptx, .txt",
        )

    os.makedirs(UPLOADS_DIR, exist_ok=True)
    saved_path = None
    try:
        with tempfile.NamedTemporaryFile(mode="wb", suffix=ext, dir=UPLOADS_DIR, delete=False) as buffer:
            saved_path = buffer.name
            total_bytes = 0
            while chunk := await file.read(64 * 1024):
                total_bytes += len(chunk)
                if total_bytes > 1_048_576:
                    raise HTTPException(status_code=413, detail="File exceeds the 1 MB upload limit.")
                buffer.write(chunk)

        extracted_text = extract_text_from_file(saved_path)
        if not extracted_text:
            raise HTTPException(status_code=400, detail="Could not extract readable text from file.")

        classification_input = f"{title} {file.filename} {extracted_text[:2000]}".strip()
        predictions = predict_tags(classification_input)

        pred_dept = normalize_dept_code(predictions["department"])
        pred_depts = [normalize_dept_code(d) for d in predictions["departments"]]
        dept_scores = dict(predictions["department_scores"])

        dept_value = (department or "").strip()
        if dept_value:
            final_depts = [normalize_dept_code(d) for d in dept_value.split(",") if d.strip()]
        else:
            final_depts = pred_depts

        cat_value = (category or "").strip()
        final_cat = cat_value if cat_value else predictions["category"]

        chunks = chunk_text(extracted_text, chunk_size=500, overlap=100)
        chunks_added = add_document_chunks(
            chunks=chunks,
            filename=os.path.basename(file.filename or "uploaded-document"),
            departments=final_depts,
            category=final_cat,
        )

        return {
            "filename": os.path.basename(file.filename or "uploaded-document"),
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
    finally:
        if saved_path and os.path.exists(saved_path):
            os.remove(saved_path)
        await file.close()



class ModerationRequest(BaseModel):
    text: str = Field(min_length=1, max_length=5000)


@app.post("/moderate", dependencies=[Depends(verify_internal_key)])
@app.post("/api/moderate", dependencies=[Depends(verify_internal_key)])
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

@app.post("/ask-ai", dependencies=[Depends(verify_internal_key)])
@app.post("/ask", dependencies=[Depends(verify_internal_key)])
def ask_ai_assistant(payload: AskRequest):
    question = payload.question.strip()
    if not question:
        raise HTTPException(status_code=400, detail="Question cannot be empty.")

    dept_filter = (
        None
        if not payload.department or payload.department.upper() == "ALL"
        else normalize_dept_code(payload.department)
    )

    try:
        try:
            matches = search_similar_chunks(
                query=question,
                top_k=payload.top_k or 4,
                department_filter=dept_filter,
            )
        except VectorStoreIntegrityError as index_error:
            # A broken/missing notes index must not disable general StudyBot answers.
            logger.warning("Document retrieval is unavailable; falling back to general StudyBot: %s", index_error)
            matches = []

        has_strong_doc_match = len(matches) > 0 and matches[0].get("score", 0.0) >= HYBRID_SIMILARITY_THRESHOLD

        if has_strong_doc_match:
            try:
                result = generate_rag_answer(
                    user_question=question,
                    department_filter=dept_filter,
                    top_k=payload.top_k or 4,
                )
            except VectorStoreIntegrityError as index_error:
                logger.warning("Document retrieval failed during answer generation; using general StudyBot: %s", index_error)
                result = generate_general_llm_answer(user_question=question, dept_filter=dept_filter)
        else:
            result = generate_general_llm_answer(user_question=question, dept_filter=dept_filter)

        if not isinstance(result, dict) or not str(result.get("answer", "")).strip():
            raise HTTPException(status_code=502, detail="The AI provider returned an empty answer.")
        return result
    except HTTPException:
        raise
    except ValueError as error:
        logger.warning("AI provider configuration is invalid: %s", error)
        raise HTTPException(status_code=503, detail="The AI answer provider is not configured.") from error
    except Exception as error:
        logger.exception("ML/RAG query failed.")
        raise HTTPException(status_code=503, detail="The AI service is temporarily unavailable.") from error
