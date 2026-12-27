import os
from dotenv import load_dotenv
from groq import Groq
from vector_store import search_similar_chunks

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ENV_PATH = os.path.join(BASE_DIR, ".env")
load_dotenv(ENV_PATH)

GROQ_MODEL = os.getenv("GROQ_MODEL", "openai/gpt-oss-120b").strip()
HYBRID_SCORE_THRESHOLD = 0.42


def get_groq_client():
    api_key = os.getenv("GROQ_API_KEY")
    if not api_key:
        raise ValueError("GROQ_API_KEY is not configured.")
    return Groq(api_key=api_key, timeout=20.0)


def generate_rag_answer(user_question, department_filter=None, top_k=4):
    retrieved_chunks = search_similar_chunks(
        query=user_question,
        top_k=top_k,
        department_filter=department_filter,
    )

    relevant_chunks = [
        chunk for chunk in (retrieved_chunks or [])
        if chunk.get("score", 0.0) >= HYBRID_SCORE_THRESHOLD
    ]

    client = get_groq_client()

    if not relevant_chunks:
        dept_note = (
            f" Tailor examples toward the {department_filter} discipline where helpful."
            if department_filter
            else ""
        )
        general_system_prompt = (
            "You are the Campus Bazaar Academic AI Assistant for students at the UET Institute of Data Science (IDS), "
            "supporting Data Science (DS), Software Engineering (SE), Business Data Analytics (BDA), Applied Computing (APC), mathematics, "
            "programming, statistics, databases, networking, algorithms, and other university subjects."
            f"{dept_note} Answer academic questions clearly and concisely using your general knowledge, even if uploaded notes do not cover the topic. "
            "No verified campus-policy or administrative source was retrieved. For current UET/IDS schedules, rules, contacts, "
            "or other campus-specific facts, state that you cannot verify the information and direct the student to official notices; do not guess."
        )

        completion = client.chat.completions.create(
            model=GROQ_MODEL,
            messages=[
                {"role": "system", "content": general_system_prompt},
                {"role": "user", "content": user_question},
            ],
            temperature=0.3,
            max_tokens=2000,
        )

        return {
            "answer": completion.choices[0].message.content.strip(),
            "sources": [],
            "mode": "General LLM",
        }

    context_blocks = []
    unique_sources = []
    seen_files = set()

    for idx, chunk in enumerate(relevant_chunks, start=1):
        block = (
            f"[Source {idx}: {chunk['filename']} | Dept: {chunk['department']} | Category: {chunk['category']}]\n"
            f"{chunk['text']}"
        )
        context_blocks.append(block)

        if chunk["filename"] not in seen_files:
            seen_files.add(chunk["filename"])
            unique_sources.append({
                "filename": chunk["filename"],
                "department": chunk["department"],
                "category": chunk["category"],
                "score": chunk["score"],
                "relevance_score": chunk["score"],
            })

    combined_context = "\n\n---\n\n".join(context_blocks)

    hybrid_system_prompt = (
        "You are the Campus Bazaar Hybrid Academic AI Assistant for students at the UET Institute of Data Science (IDS). "
        "Use provided course-note excerpts as the primary source for course-specific details and identify the filename when you rely on an excerpt. "
        "You are also a general academic tutor: answer the full academic question even when the notes are incomplete, by supplementing with "
        "reliable general subject knowledge. Clearly distinguish note-supported details from general explanation when that distinction matters. "
        "Never imply that a claim appears in the uploaded notes unless it is present in the supplied excerpts. If the question asks about current "
        "UET/IDS policies, schedules, contacts, or other institution-specific facts not in the excerpts, say that you cannot verify them."
    )

    user_prompt = (
        f"Course Note Excerpts:\n{combined_context}\n\n"
        f"Student Question: {user_question}"
    )

    completion = client.chat.completions.create(
        model=GROQ_MODEL,
        messages=[
            {"role": "system", "content": hybrid_system_prompt},
            {"role": "user", "content": user_prompt},
        ],
        temperature=0.3,
        max_tokens=2000,
    )

    answer_text = completion.choices[0].message.content.strip()

    return {
        "answer": answer_text,
        "sources": unique_sources,
        "mode": "Hybrid RAG + LLM",
    }


if __name__ == "__main__":
    test_query = "What is the time complexity of a Binary Search Tree?"
    response = generate_rag_answer(test_query)
    print("=== AI Answer ===")
    print(response["answer"])
    print("\n=== Sources Used ===")
    print(response["sources"])