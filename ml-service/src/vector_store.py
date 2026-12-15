import json
import os
import faiss
import numpy as np
from sentence_transformers import SentenceTransformer

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
INDEX_DIR = os.path.join(BASE_DIR, "data", "faiss_index")
INDEX_FILE = os.path.join(INDEX_DIR, "campus_bazaar.index")
METADATA_FILE = os.path.join(INDEX_DIR, "chunks_metadata.json")

EMBEDDING_MODEL_NAME = "all-MiniLM-L6-v2"
EMBEDDING_DIM = 384

_model = None


def get_embedding_model():
    global _model
    if _model is None:
        _model = SentenceTransformer(EMBEDDING_MODEL_NAME)
    return _model


def load_or_create_index():
    os.makedirs(INDEX_DIR, exist_ok=True)
    if os.path.exists(INDEX_FILE) and os.path.exists(METADATA_FILE):
        index = faiss.read_index(INDEX_FILE)
        with open(METADATA_FILE, mode="r", encoding="utf-8") as file:
            metadata = json.load(file)
        return index, metadata

    index = faiss.IndexFlatIP(EMBEDDING_DIM)
    return index, []


def save_index(index, metadata):
    os.makedirs(INDEX_DIR, exist_ok=True)
    faiss.write_index(index, INDEX_FILE)
    with open(METADATA_FILE, mode="w", encoding="utf-8") as file:
        json.dump(metadata, file, indent=2, ensure_ascii=False)


def add_document_chunks(chunks, filename, departments, category):
    if not chunks:
        return 0

    if isinstance(departments, str):
        departments = [departments]
    departments = [d.strip().upper() for d in departments if d.strip()]

    model = get_embedding_model()
    embeddings = model.encode(chunks, convert_to_numpy=True, normalize_embeddings=True)
    embeddings = np.array(embeddings, dtype="float32")

    index, metadata = load_or_create_index()
    index.add(embeddings)

    for i in range(len(chunks)):
        metadata.append({
            "chunk_id": len(metadata),
            "filename": filename,
            "department": departments[0],
            "departments": departments,
            "category": category,
            "text": chunks[i],
        })

    save_index(index, metadata)
    return len(chunks)


def search_similar_chunks(query, top_k=4, department_filter=None):
    index, metadata = load_or_create_index()
    if index.ntotal == 0 or not metadata:
        return []

    model = get_embedding_model()
    query_vec = model.encode([query], convert_to_numpy=True, normalize_embeddings=True)
    query_vec = np.array(query_vec, dtype="float32")

    search_k = min(index.ntotal, top_k * 3) if department_filter else min(index.ntotal, top_k)
    scores, indices = index.search(query_vec, search_k)

    results = []
    for score, idx in zip(scores[0], indices[0]):
        if idx == -1 or idx >= len(metadata):
            continue
        item = metadata[idx]
        item_depts = item.get("departments", [item.get("department", "")])
        item_depts_upper = [d.upper() for d in item_depts]

        if department_filter and department_filter.upper() != "ALL":
            if department_filter.upper() not in item_depts_upper:
                continue

        results.append({
            "score": round(float(score), 4),
            "filename": item["filename"],
            "department": ", ".join(item_depts_upper),
            "departments": item_depts_upper,
            "category": item["category"],
            "text": item["text"],
        })

        if len(results) >= top_k:
            break

    return results


if __name__ == "__main__":
    sample_chunks = [
        "Binary Search Trees allow O(log n) average search, insertion, and deletion when balanced.",
        "Normalization in relational databases reduces data redundancy through 1NF, 2NF, and 3NF.",
    ]
    added = add_document_chunks(sample_chunks, "dsa_db_notes.pdf", "APC", "Notes")
    print(f"Indexed {added} chunks.")
    hits = search_similar_chunks("What is the time complexity of Binary Search Tree?", top_k=2)
    print("Top search result:", hits[0])