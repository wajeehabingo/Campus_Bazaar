import csv
import os
import joblib
import numpy as np
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.linear_model import LogisticRegression
from sklearn.metrics import accuracy_score, classification_report
from sklearn.model_selection import train_test_split


BASE_DIR = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DATASET_PATH = os.path.join(BASE_DIR, "data", "training_dataset.csv")
MODELS_DIR = os.path.join(BASE_DIR, "models")

VECTORIZER_PATH = os.path.join(MODELS_DIR, "tfidf_vectorizer.pkl")
DEPT_MODEL_PATH = os.path.join(MODELS_DIR, "dept_classifier.pkl")
CAT_MODEL_PATH = os.path.join(MODELS_DIR, "cat_classifier.pkl")


def load_dataset(csv_path):
    texts = []
    departments = []
    categories = []

    with open(csv_path, mode="r", encoding="utf-8") as file:
        reader = csv.DictReader(file)
        for row in reader:
            text_val = row["text"].strip()
            dept_val = row["department"].strip()
            cat_val = row["category"].strip()
            if text_val and dept_val and cat_val:
                texts.append(text_val)
                departments.append(dept_val)
                categories.append(cat_val)

    return texts, departments, categories


def train_and_evaluate():
    if not os.path.exists(DATASET_PATH):
        raise FileNotFoundError(f"Dataset not found at {DATASET_PATH}")

    os.makedirs(MODELS_DIR, exist_ok=True)
    texts, departments, categories = load_dataset(DATASET_PATH)

    indices = list(range(len(texts)))
    train_idx, test_idx = train_test_split(
        indices, test_size=0.2, random_state=42, stratify=departments
    )

    X_train_text = [texts[i] for i in train_idx]
    X_test_text = [texts[i] for i in test_idx]

    y_dept_train = [departments[i] for i in train_idx]
    y_dept_test = [departments[i] for i in test_idx]

    y_cat_train = [categories[i] for i in train_idx]
    y_cat_test = [categories[i] for i in test_idx]

    vectorizer = TfidfVectorizer(lowercase=True, stop_words="english", ngram_range=(1, 2))
    X_train_vec = vectorizer.fit_transform(X_train_text)
    X_test_vec = vectorizer.transform(X_test_text)

    dept_model = LogisticRegression(max_iter=1000, random_state=42)
    dept_model.fit(X_train_vec, y_dept_train)

    cat_model = LogisticRegression(max_iter=1000, random_state=42)
    cat_model.fit(X_train_vec, y_cat_train)

    dept_preds = dept_model.predict(X_test_vec)
    cat_preds = cat_model.predict(X_test_vec)

    print("=== Department Classifier Evaluation (80/20 Split) ===")
    print(f"Accuracy: {accuracy_score(y_dept_test, dept_preds):.2%}")
    print(classification_report(y_dept_test, dept_preds, zero_division=0))

    print("=== Category Classifier Evaluation (80/20 Split) ===")
    print(f"Accuracy: {accuracy_score(y_cat_test, cat_preds):.2%}")
    print(classification_report(y_cat_test, cat_preds, zero_division=0))

    joblib.dump(vectorizer, VECTORIZER_PATH)
    joblib.dump(dept_model, DEPT_MODEL_PATH)
    joblib.dump(cat_model, CAT_MODEL_PATH)
    print(f"Saved trained models to {MODELS_DIR}")


def predict_tags(text, dept_threshold=0.22):
    vectorizer = joblib.load(VECTORIZER_PATH)
    dept_model = joblib.load(DEPT_MODEL_PATH)
    cat_model = joblib.load(CAT_MODEL_PATH)

    features = vectorizer.transform([text])

    # Multi-department probability evaluation
    dept_probs = dept_model.predict_proba(features)[0]
    dept_classes = dept_model.classes_

    ranked_depts = sorted(
        zip(dept_classes, dept_probs),
        key=lambda x: x[1],
        reverse=True,
    )

    primary_dept, primary_prob = ranked_depts[0]
    matched_departments = []
    dept_scores = {}

    for dept_name, prob in ranked_depts:
        rounded_pct = round(float(prob) * 100, 2)
        dept_scores[dept_name] = rounded_pct
        if prob >= dept_threshold:
            matched_departments.append(dept_name)

    if not matched_departments:
        matched_departments = [primary_dept]

    # Category prediction
    cat_pred = cat_model.predict(features)[0]
    cat_prob = float(np.max(cat_model.predict_proba(features)[0]))

    return {
        "department": primary_dept,
        "departments": matched_departments,
        "department_confidence": round(float(primary_prob) * 100, 2),
        "department_scores": dept_scores,
        "category": cat_pred,
        "category_confidence": round(cat_prob * 100, 2),
    }


if __name__ == "__main__":
    sample = "Euclidean Vector Spaces Linear Algebra eigenvalues matrices inner product"
    print(predict_tags(sample))