import os
import sys

BASE_DIR = os.path.dirname(os.path.abspath(__file__))
SRC_DIR = os.path.join(BASE_DIR, "src")
if SRC_DIR not in sys.path:
    sys.path.insert(0, SRC_DIR)

from vector_store import VectorStoreIntegrityError, rebuild_index_from_metadata


if __name__ == "__main__":
    confirmation = input(
        "This rebuild uses the stored chunk metadata as the source of truth and writes a new atomic index bundle. "
        "Type REBUILD VECTOR INDEX to continue: "
    )
    if confirmation != "REBUILD VECTOR INDEX":
        print("Rebuild cancelled; no files were changed.")
        raise SystemExit(1)

    try:
        rebuilt_count = rebuild_index_from_metadata()
    except VectorStoreIntegrityError as error:
        print(f"Rebuild refused: {error}", file=sys.stderr)
        raise SystemExit(1) from error

    print(f"Rebuilt the FAISS index from {rebuilt_count} stored text chunks.")
    print("The original legacy index and metadata files were preserved.")
