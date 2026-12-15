def chunk_text(text, chunk_size=500, overlap=100):
    words = text.split()
    if not words:
        return []

    chunks = []
    start = 0
    total_words = len(words)

    while start < total_words:
        end = start + chunk_size
        chunk = " ".join(words[start:end])
        chunks.append(chunk)

        if end >= total_words:
            break
        start += chunk_size - overlap

    return chunks


if __name__ == "__main__":
    sample = "Data structures and algorithms form the foundation of computer science. " * 120
    result = chunk_text(sample, chunk_size=100, overlap=20)
    print(f"Total chunks created: {len(result)}")
    print("First chunk preview:", result[0][:120], "...")