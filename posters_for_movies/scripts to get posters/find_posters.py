#!/usr/bin/env python3
"""
Поиск постеров для фильмов из missing.log.

Источники (по приоритету):
  1. TMDB API — основной, лучше покрывает региональные фильмы.
  2. Wikipedia API — fallback, если TMDB не нашёл.

Выход:
  missed_links.txt   — найденные ссылки (индекс<TAB>URL)
  missing_links.txt  — не найденные (индекс<TAB>исходный_битый_URL)

Использование:
  python3 find_posters.py            # db.csv и missing.log в текущей папке
  python3 find_posters.py db.csv missing.log

Зависимости: только стандартная библиотека Python 3.
"""

import csv, re, io, sys, json, time, urllib.parse, urllib.request, urllib.error

# ===== Настройки =====
TMDB_API_KEY = "7794cbd1f909c449f39098d4f59d3f22"
# Размер постера TMDB. Варианты: w92, w154, w185, w342, w500, w780, original.
# w92 (~92×138) ближе всего к исходным amazon-превью (~67×98).
TMDB_POSTER_SIZE = "w92"

WIKI_THUMB_SIZE = 100   # для Wikipedia fallback
DELAY = 0.25            # пауза между запросами
TIMEOUT = 15
UA = "PosterFinder/1.0"
# =====================

TMDB_API = "https://api.themoviedb.org/3"
TMDB_IMG = "https://image.tmdb.org/t/p"
WIKI_API = "https://en.wikipedia.org/w/api.php"

def http_get_json(url):
    req = urllib.request.Request(url, headers={"User-Agent": UA})
    with urllib.request.urlopen(req, timeout=TIMEOUT) as r:
        return json.loads(r.read())

# ---------- Парсинг входных файлов ----------

def load_indices(path):
    out = []
    with open(path) as f:
        for line in f:
            m = re.match(r'(\d+)\.jpg\t[^\t]+\t(.+)', line)
            if m:
                out.append((int(m.group(1)), m.group(2).strip()))
    return out

def load_titles(path):
    with open(path, encoding='latin-1') as f:
        raw = [ln.rstrip('\r\n') for ln in f]
    titles = {}
    for i, line in enumerate(raw[1:]):
        s = line.rstrip(';').strip()
        if s.startswith('"') and s.endswith('"'):
            s = s[1:-1]
        s = s.replace('""', '"')
        # Чистим мохибаку (U+FFFD прочитанная как latin-1)
        s = re.sub(r'(\xef\xbf\xbd)+', '', s)
        m = re.match(r'^https://[^,]*?\.jpg,(.+)$', s) or re.match(r'^https://.*?\.jpg,(.+)$', s)
        if not m:
            continue
        try:
            parsed = next(csv.reader(io.StringIO(m.group(1))))
        except StopIteration:
            continue
        if len(parsed) >= 2:
            titles[i] = (parsed[0].strip(), parsed[1].strip())
    return titles

# ---------- TMDB ----------

def tmdb_find_poster(title, year):
    """Возвращает URL постера через TMDB или None."""
    # 1) поиск с указанием года — самый точный
    params = {
        "api_key": TMDB_API_KEY,
        "query": title,
        "include_adult": "false",
        "language": "en-US",
    }
    if year and re.match(r'^\d{4}$', str(year)):
        params["year"] = year
    url = f"{TMDB_API}/search/movie?" + urllib.parse.urlencode(params)
    try:
        data = http_get_json(url)
    except Exception:
        return None
    results = data.get("results", [])
    # Если с годом ничего — пробуем без года
    if not results and "year" in params:
        params.pop("year")
        url = f"{TMDB_API}/search/movie?" + urllib.parse.urlencode(params)
        try:
            data = http_get_json(url)
            results = data.get("results", [])
        except Exception:
            pass
    for r in results:
        poster_path = r.get("poster_path")
        if poster_path:
            return f"{TMDB_IMG}/{TMDB_POSTER_SIZE}{poster_path}"
    return None

# ---------- Wikipedia fallback ----------

def wiki_get(params):
    qs = urllib.parse.urlencode({**params, "format": "json"})
    return http_get_json(f"{WIKI_API}?{qs}")

def wiki_find_poster(title, year):
    queries = []
    if year:
        queries.append(f'"{title}" {year} film')
    queries.append(f'"{title}" film')
    queries.append(title)
    page_title = None
    for q in queries:
        try:
            r = wiki_get({"action": "query", "list": "search",
                          "srsearch": q, "srlimit": 3})
            hits = r.get("query", {}).get("search", [])
            if hits:
                page_title = hits[0]["title"]
                break
        except Exception:
            continue
        time.sleep(DELAY)
    if not page_title:
        return None
    try:
        r = wiki_get({
            "action": "query",
            "prop": "pageimages",
            "piprop": "thumbnail|original",
            "pithumbsize": WIKI_THUMB_SIZE,
            "titles": page_title,
        })
        for _, p in r.get("query", {}).get("pages", {}).items():
            if (t := p.get("thumbnail", {}).get("source")):
                return t
            if (o := p.get("original", {}).get("source")):
                return o
    except Exception:
        return None
    return None

# ---------- Главный цикл ----------

def main():
    db_path  = sys.argv[1] if len(sys.argv) > 1 else "db.csv"
    log_path = sys.argv[2] if len(sys.argv) > 2 else "missing.log"

    indices = load_indices(log_path)
    titles  = load_titles(db_path)
    total = len(indices)
    print(f"Всего фильмов для поиска: {total}")
    print(f"Источники: TMDB (основной, ключ {TMDB_API_KEY[:6]}…) + Wikipedia (fallback)")
    print(f"Размер постера TMDB: {TMDB_POSTER_SIZE}")
    print("---")

    found_path = "missed_links.txt"
    nf_path    = "missing_links.txt"
    stats = {"tmdb": 0, "wiki": 0, "none": 0, "notitle": 0}

    with open(found_path, "w") as fout, open(nf_path, "w") as fnf:
        for n, (idx, broken_url) in enumerate(indices, 1):
            t = titles.get(idx)
            if not t:
                fnf.write(f"{idx:03d}\t{broken_url}\n")
                fnf.flush()
                stats["notitle"] += 1
                print(f"[{n:>3}/{total}] {idx:03d}: нет названия в CSV — пропуск")
                continue
            title, year = t
            print(f"[{n:>3}/{total}] {idx:03d}: {title} ({year}) ...", end=" ", flush=True)

            url = None
            source = None
            try:
                url = tmdb_find_poster(title, year)
                if url:
                    source = "tmdb"
            except Exception as e:
                print(f"[tmdb err: {e}]", end=" ")
            if not url:
                time.sleep(DELAY)
                try:
                    url = wiki_find_poster(title, year)
                    if url:
                        source = "wiki"
                except Exception as e:
                    print(f"[wiki err: {e}]", end=" ")

            if url:
                fout.write(f"{idx:03d}\t{url}\n")
                fout.flush()
                stats[source] += 1
                print(f"OK ({source})")
            else:
                fnf.write(f"{idx:03d}\t{broken_url}\n")
                fnf.flush()
                stats["none"] += 1
                print("не найдено")
            time.sleep(DELAY)

    print()
    print("Итог:")
    print(f"  Найдено через TMDB:      {stats['tmdb']}")
    print(f"  Найдено через Wikipedia: {stats['wiki']}")
    print(f"  Не найдено:              {stats['none']}")
    print(f"  Без названия в CSV:      {stats['notitle']}")
    print(f"  Файлы:                   {found_path}, {nf_path}")

if __name__ == "__main__":
    main()