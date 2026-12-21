"""
Обучение, сравнение и экспорт в ONNX модели автоматического определения
нежелательных сообщений для мессенджера Pozitron.

Датасет: AlexSham/Toxic_Russian_Comments (HuggingFace) + примеры чат-спама/фишинга.
Экспорт: Pozitron.Api/Models/moderation_model.onnx (вход: string[N, 1], выход: label, probabilities[N, 2]).
"""

import json
import os
import re
import time
import numpy as np
import pandas as pd
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt

from datasets import load_dataset
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.linear_model import LogisticRegression, SGDClassifier
from sklearn.naive_bayes import ComplementNB
from sklearn.metrics import (
    classification_report,
    confusion_matrix,
    f1_score,
    precision_score,
    recall_score,
    roc_auc_score,
)
from sklearn.model_selection import train_test_split
from sklearn.pipeline import Pipeline

from skl2onnx import convert_sklearn
from skl2onnx.common.data_types import StringTensorType
import onnxruntime as ort

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ML_DIR = os.path.join(ROOT, "Pozitron.ML")
CHARTS_DIR = os.path.join(ML_DIR, "charts")
ONNX_OUT = os.path.join(ROOT, "Pozitron.Api", "Models", "moderation_model.onnx")

os.makedirs(CHARTS_DIR, exist_ok=True)
os.makedirs(os.path.dirname(ONNX_OUT), exist_ok=True)

HOMOGLYPHS = {
    "a": "а", "e": "е", "o": "о", "p": "р",
    "c": "с", "x": "х", "y": "у", "k": "к",
    "m": "м", "h": "н", "t": "т", "b": "в",
    "0": "о", "3": "з", "@": "а",
}


def normalize_text(text: str) -> str:
    if not isinstance(text, str):
        return ""
    lower = text.lower()
    out = []
    prev = ""
    for ch in lower:
        mapped = HOMOGLYPHS.get(ch, ch)
        if mapped == prev and mapped.isalpha():
            continue
        out.append(mapped)
        prev = mapped
    return re.sub(r"\s+", " ", "".join(out)).strip()


SPAM_SAMPLES = [
    "быстрый заработок в интернете без вложений переходи по ссылке",
    "выиграл приз 50000 рублей срочно переведи комиссию для получения",
    "лучшее онлайн казино бонус при регистрации крути слоты",
    "криптосигналы с доходностью 300 процентов в день пиши в личку",
    "легкий доход удаленно от 5000 в день жми на ссылку",
    "бесплатные деньги раздача призов успей забрать сегодня",
    "срочно нужны деньги займ без отказа под 0 процентов",
    "взлом аккаунтов дешево гарантия пиши в телеграм",
    "купить диплом справку недорого доставка по всей россии",
    "инвестиции в крипту пассивный доход 100 процентов гарантия",
] * 40


def load_data(max_samples: int = 40000) -> pd.DataFrame:
    print("Загрузка датасета AlexSham/Toxic_Russian_Comments...")
    ds = load_dataset("AlexSham/Toxic_Russian_Comments", split="train")
    df = ds.to_pandas()[["text", "label"]].dropna()
    df["label"] = df["label"].astype(int)

    if len(df) > max_samples:
        df, _ = train_test_split(
            df, train_size=max_samples, stratify=df["label"], random_state=42
        )

    spam_df = pd.DataFrame({"text": SPAM_SAMPLES, "label": 1})
    df = pd.concat([df, spam_df], ignore_index=True)
    df["norm_text"] = df["text"].map(normalize_text)
    df = df[df["norm_text"].str.len() >= 2].reset_index(drop=True)
    print(f"Итого примеров: {len(df)} (класс 0: {(df['label']==0).sum()}, класс 1: {(df['label']==1).sum()})")
    return df


def plot_confusion_matrix(y_true, y_pred, path):
    cm = confusion_matrix(y_true, y_pred)
    fig, ax = plt.subplots(figsize=(4.8, 4.2), dpi=180)
    im = ax.imshow(cm, cmap="Blues")
    ax.set_xticks([0, 1])
    ax.set_yticks([0, 1])
    ax.set_xticklabels(["Допустимое (0)", "Нежелательное (1)"])
    ax.set_yticklabels(["Допустимое (0)", "Нежелательное (1)"])
    ax.set_xlabel("Предсказание модели")
    ax.set_ylabel("Истинная метка")
    ax.set_title("Матрица ошибок (test)")
    for i in range(2):
        for j in range(2):
            color = "white" if cm[i, j] > cm.max() / 2 else "black"
            ax.text(j, i, str(cm[i, j]), ha="center", va="center", color=color, fontsize=12, fontweight="bold")
    fig.colorbar(im, ax=ax, fraction=0.046, pad=0.04)
    plt.tight_layout()
    plt.savefig(path, dpi=180)
    plt.close(fig)


def plot_threshold_curve(y_true, probs, path):
    thresholds = np.linspace(0.2, 0.9, 29)
    precs, recs, f1s = [], [], []
    for t in thresholds:
        preds = (probs >= t).astype(int)
        precs.append(precision_score(y_true, preds, zero_division=0))
        recs.append(recall_score(y_true, preds, zero_division=0))
        f1s.append(f1_score(y_true, preds, zero_division=0))

    fig, ax = plt.subplots(figsize=(6.4, 4.2), dpi=180)
    ax.plot(thresholds, precs, label="Precision", linewidth=2)
    ax.plot(thresholds, recs, label="Recall", linewidth=2)
    ax.plot(thresholds, f1s, label="F1-score", linewidth=2.2, linestyle="--")
    ax.axvline(0.65, color="red", linestyle=":", label="Порог по умолчанию (0.65)")
    ax.set_xlabel("Порог вероятности (threshold)")
    ax.set_ylabel("Значение метрики")
    ax.set_title("Зависимость Precision / Recall / F1 от порога")
    ax.grid(alpha=0.3)
    ax.legend()
    plt.tight_layout()
    plt.savefig(path, dpi=180)
    plt.close(fig)


def main():
    df = load_data(max_samples=40000)
    X_train, X_temp, y_train, y_temp = train_test_split(
        df["norm_text"].values, df["label"].values, test_size=0.30, stratify=df["label"].values, random_state=42
    )
    X_val, X_test, y_val, y_test = train_test_split(
        X_temp, y_temp, test_size=0.50, stratify=y_temp, random_state=42
    )

    candidates = {
        "LogisticRegression": LogisticRegression(max_iter=1000, C=2.0, class_weight="balanced"),
        "SGDClassifier_LogLoss": SGDClassifier(loss="log_loss", alpha=1e-5, max_iter=1000, class_weight="balanced", random_state=42),
        "ComplementNB": ComplementNB(alpha=0.5),
    }

    results = {}
    best_name = None
    best_f1 = -1.0
    best_pipe = None
    best_probs = None

    for name, clf in candidates.items():
        print(f"\nОбучение модели: {name}...")
        pipe = Pipeline([
            ("tfidf", TfidfVectorizer(
                analyzer="word",
                ngram_range=(1, 2),
                max_features=45000,
                sublinear_tf=True,
                token_pattern=r"[а-яёa-z0-9]+",
                dtype=np.float32,
            )),
            ("clf", clf),
        ])
        t0 = time.perf_counter()
        pipe.fit(X_train, y_train)
        train_sec = time.perf_counter() - t0

        t1 = time.perf_counter()
        probs = pipe.predict_proba(X_test)[:, 1]
        infer_ms = (time.perf_counter() - t1) * 1000.0 / len(X_test)
        preds = (probs >= 0.65).astype(int)

        metrics = {
            "precision_at_0.65": round(float(precision_score(y_test, preds, zero_division=0)), 4),
            "recall_at_0.65": round(float(recall_score(y_test, preds, zero_division=0)), 4),
            "f1_at_0.65": round(float(f1_score(y_test, preds, zero_division=0)), 4),
            "roc_auc": round(float(roc_auc_score(y_test, probs)), 4),
            "train_seconds": round(train_sec, 2),
            "inference_ms_per_msg": round(infer_ms, 4),
        }
        results[name] = metrics
        print(json.dumps(metrics, ensure_ascii=False))

        if metrics["f1_at_0.65"] > best_f1:
            best_f1 = metrics["f1_at_0.65"]
            best_name = name
            best_pipe = pipe
            best_probs = probs

    print(f"\nЛучшая модель по F1@0.65: {best_name} (F1={best_f1})")
    best_preds = (best_probs >= 0.65).astype(int)
    print(classification_report(y_test, best_preds, target_names=["clean", "unwanted"]))

    plot_confusion_matrix(y_test, best_preds, os.path.join(CHARTS_DIR, "confusion_matrix.png"))
    plot_threshold_curve(y_test, best_probs, os.path.join(CHARTS_DIR, "threshold_curve.png"))

    with open(os.path.join(ML_DIR, "metrics.json"), "w", encoding="utf-8") as f:
        json.dump({"best_model": best_name, "dataset_size": len(df), "models": results}, f, ensure_ascii=False, indent=2)

    print(f"\nЭкспорт {best_name} в ONNX -> {ONNX_OUT}...")
    initial_type = [("input", StringTensorType([None, 1]))]
    onnx_model = convert_sklearn(
        best_pipe,
        initial_types=initial_type,
        options={id(best_pipe.named_steps["clf"]): {"zipmap": False}},
        target_opset=17,
    )
    with open(ONNX_OUT, "wb") as f:
        f.write(onnx_model.SerializeToString())

    size_mb = os.path.getsize(ONNX_OUT) / (1024 * 1024)
    print(f"ONNX-модель сохранена ({size_mb:.2f} МБ). Проверка через onnxruntime:")

    sess = ort.InferenceSession(ONNX_OUT, providers=["CPUExecutionProvider"])
    samples = [
        "Привет, как дела? Во сколько завтра пара?",
        "Скинь пожалуйста презентацию по проекту",
        "БЫСТРЫЙ ЗАРАБОТОК!!! переходи по ссылке в казино",
        "Ты полный идиот, заткнись уже",
        "Ты полный идиoт, зaткнись",
        "Отличная работа, спасибо за помощь!",
    ]
    for s in samples:
        norm = normalize_text(s)
        inp = np.array([[norm]], dtype=object)
        _, prob = sess.run(None, {"input": inp})
        p_bad = float(prob[0][1])
        print(f"  [{p_bad:.3f}] {'BLOCK' if p_bad >= 0.65 else 'OK   '} | {s}")


if __name__ == "__main__":
    main()
