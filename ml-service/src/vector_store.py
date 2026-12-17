import base64
import json
import os
import tempfile
import threading
import faiss
import numpy as np
from sentence_transformers import SentenceTransformer

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
INDEX_DIR = os.path.join(BASE_DIR, "data", "faiss_index")
INDEX_FILE = os.path.join(INDEX_DIR, "campus_bazaar.index")
METADATA_FILE = os.path.join(INDEX_DIR, "chunks_metadata.json")
INDEX_BUNDLE_FILE = os.path.join(INDEX_DIR, "campus_bazaar_store.json")

EMBEDDING_MODEL_NAME = "all-MiniLM-L6-v2"
EMBEDDING_DIM = 384


class VectorStoreIntegrityError(RuntimeError):
    pass


_model = None
_index_lock = threading.RLock()


def get_embedding_model():
    global _model
    if _model is None:
        _model = SentenceTransformer(EMBEDDING_MODEL_NAME)
    return _model


def load_or_create_index():
    os.makedirs(INDEX_DIR, exist_ok=True)
    if os.path.exists(INDEX_BUNDLE_FILE):
        try:
            with open(INDEX_BUNDLE_FILE, mode="r", encoding="utf-8") as file:
                bundle = json.load(file)
            if bundle.get("format_version") != 1 or bundle.get("dimension") != EMBEDDING_DIM:
                raise VectorStoreIntegrityError("Vector store bundle has an unsupported format or embedding dimension.")
            metadata = bundle.get("metadata")
            if not isinstance(metadata, list):
                raise VectorStoreIntegrityError("Vector store bundle metadata is invalid.")
            serialized = base64.b64decode(bundle["index"], validate=True)
            index = faiss.deserialize_index(np.frombuffer(serialized, dtype="uint8"))
        except (json.JSONDecodeError, KeyError, TypeError, ValueError) as error:
            raise VectorStoreIntegrityError("Vector store bundle is invalid; preserve it and rebuild from trusted source documents.") from error
        if index.d != EMBEDDING_DIM or index.ntotal != len(metadata):
            raise VectorStoreIntegrityError(
                f"Vector index contains {index.ntotal} entries but metadata contains {len(metadata)}. "
                "Preserve the store and rebuild it from trusted source documents."
            )
        return index, metadata

    index_exists = os.path.exists(INDEX_FILE)
    metadata_exists = os.path.exists(METADATA_FILE)
    if index_exists != metadata_exists:
        raise VectorStoreIntegrityError(
            "Only one legacy vector-store file exists. Preserve both files and rebuild from trusted source documents."
        )
    if index_exists:
        index = faiss.read_index(INDEX_FILE)
        with open(METADATA_FILE, mode="r", encoding="utf-8") as file:
            metadata = json.load(file)
        if not isinstance(metadata, list) or index.d != EMBEDDING_DIM or index.ntotal != len(metadata):
            raise VectorStoreIntegrityError(
                f"Vector index contains {index.ntotal} entries but metadata contains "
                f"{len(metadata) if isinstance(metadata, list) else 'an invalid record count'}. "
                "Preserve the legacy files and rebuild from trusted source documents."
            )
        return index, metadata

    return faiss.IndexFlatIP(EMBEDDING_DIM), []


def save_index(index, metadata):
    if index.d != EMBEDDING_DIM or index.ntotal != len(metadata):
        raise VectorStoreIntegrityError("Refusing to save a vector store whose index and metadata do not match.")
    os.makedirs(INDEX_DIR, exist_ok=True)
    serialized_index = base64.b64encode(faiss.serialize_index(index).tobytes()).decode("ascii")
    bundle = {
        "format_version": 1,
        "dimension": EMBEDDING_DIM,
        "index": serialized_index,
        "metadata": metadata,
    }
    file_descriptor, temporary_path = tempfile.mkstemp(prefix="campus_bazaar_store_", suffix=".tmp", dir=INDEX_DIR)
    try:
        with os.fdopen(file_descriptor, mode="w", encoding="utf-8") as file:
            json.dump(bundle, file, indent=2, ensure_ascii=False)
            file.flush()
            os.fsync(file.fileno())
        os.replace(temporary_path, INDEX_BUNDLE_FILE)
    finally:
        if os.path.exists(temporary_path):
            os.remove(temporary_path)


def rebuild_index_from_metadata():
    if not os.path.exists(METADATA_FILE):
        raise VectorStoreIntegrityError("No legacy metadata file is available to rebuild the vector index.")

    with open(METADATA_FILE, mode="r", encoding="utf-8") as file:
        metadata = json.load(file)
    if not isinstance(metadata, list) or not metadata:
        raise VectorStoreIntegrityError("Legacy metadata is empty or invalid; rebuild from original source documents instead.")

    texts = []
    for position, item in enumerate(metadata):
        if not isinstance(item, dict) or not isinstance(item.get("text"), str) or not item["text"].strip():
            raise VectorStoreIntegrityError(f"Legacy metadata record {position} has no usable text.")
        if not isinstance(item.get("filename"), str) or not isinstance(item.get("category"), str):
            raise VectorStoreIntegrityError(f"Legacy metadata record {position} is missing required source metadata.")
        texts.append(item["text"])

    model = get_embedding_model()
    embeddings = model.encode(texts, convert_to_numpy=True, normalize_embeddings=True)
    embeddings = np.asarray(embeddings, dtype="float32")
    if embeddings.shape != (len(metadata), EMBEDDING_DIM):
        raise VectorStoreIntegrityError("The embedding model returned an invalid shape; the existing store was not changed.")

    rebuilt_index = faiss.IndexFlatIP(EMBEDDING_DIM)
    rebuilt_index.add(embeddings)
    save_index(rebuilt_index, metadata)
    return len(metadata)


def add_document_chunks(chunks, filename, departments, category):
    if not chunks:
        return 0

    if isinstance(departments, str):
        departments = [departments]
    departments = [d.strip().upper() for d in departments if d.strip()]
    if not departments:
        departments = [""]

    model = get_embedding_model()
    embeddings = model.encode(chunks, convert_to_numpy=True, normalize_embeddings=True)
    embeddings = np.array(embeddings, dtype="float32")

    with _index_lock:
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