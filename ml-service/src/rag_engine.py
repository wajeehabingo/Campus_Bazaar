import os
from dotenv import load_dotenv
from groq import Groq
from vector_store import search_similar_chunks

BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ENV_PATH = os.path.join(BASE_DIR, ".env")
load_dotenv(ENV_PATH)

GROQ_MODEL = "openai/gpt-oss-120b"


def get_groq_client():
    api_key = os.getenv("GROQ_API_KEY")
    if not api_key:
        raise ValueError("GROQ_API_KEY is missing. Add it to ml-service/.env")
    return Groq(api_key=api_key)


def generate_rag_answer(user_question, department_filter=None, top_k=4):
    retrieved_chunks = search_similar_chunks(
        query=user_question,
        top_k=top_k,
        department_filter=department_filter,
    )

    if not retrieved_chunks:
        return {
            "answer": "I could not find any matching notes in the Campus Bazaar knowledge base for that question yet. Try uploading relevant lecture notes or selecting 'All Departments'.",
            "sources": [],
        }

    context_blocks = []
    unique_sources = []
    seen_files = set()

    for idx, chunk in enumerate(retrieved_chunks, start=1):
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
                "relevance_score": chunk["score"],
            })

    combined_context = "\n\n---\n\n".join(context_blocks)

    system_prompt = (
        "You are the Campus Bazaar Academic AI Assistant for students at the UET Institute of Data Science (IDS). "
        "Answer the student's question clearly, accurately, and concisely using ONLY the provided course note excerpts. "
        "Cite the source filename(s) when referencing specific concepts. "
        "If the provided excerpts do not contain enough information to fully answer the question, state that clearly instead of guessing."
    )

    user_prompt = (
        f"Course Note Excerpts:\n{combined_context}\n\n"
        f"Student Question: {user_question}"
    )

    client = get_groq_client()
    completion = client.chat.completions.create(
        model=GROQ_MODEL,
        messages=[
            {"role": "system", "content": system_prompt},
            {"role": "user", "content": user_prompt},
        ],
        temperature=0.2,
        max_tokens=700,
    )

    answer_text = completion.choices[0].message.content.strip()

    return {
        "answer": answer_text,
        "sources": unique_sources,
    }


if __name__ == "__main__":
    test_query = "What is the time complexity of a Binary Search Tree?"
    response = generate_rag_answer(test_query)
    print("=== AI Answer ===")
    print(response["answer"])
    print("\n=== Sources Used ===")
    print(response["sources"])