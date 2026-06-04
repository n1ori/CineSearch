#!/bin/bash
# Скачивание картинок из db.csv с возобновлением, прогресс-баром
# и логом пропущенных (HTTP-ошибки).
# Использование: ./dl.sh [путь_к_csv]

set -u

# ===== Настройки =====
CSV_FILE="${1:-db.csv}"
PROGRESS_FILE="progress.log"
MISSING_FILE="missing.log"
DELAY=1                          # пауза между запросами в секундах
MAX_RETRIES=2                    # ретраи curl (для транзиентных ошибок)
TIMEOUT=30                       # таймаут одного запроса в секундах
PAD=3                            # ширина имени файла (000.jpg, 001.jpg, ...)
UA="Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36"
# =====================

if [[ ! -f "$CSV_FILE" ]]; then
    echo "Ошибка: файл '$CSV_FILE' не найден."
    exit 1
fi

if ! command -v curl >/dev/null 2>&1; then
    echo "Ошибка: не установлен curl. Установите: sudo apt install curl"
    exit 1
fi

# ===== Миграция имён со старого формата =====
migrated=0
shopt -s nullglob
for f in [0-9].jpg [0-9][0-9].jpg; do
    num="${f%.jpg}"
    new=$(printf "%0${PAD}d.jpg" "$num")
    if [[ "$f" != "$new" && ! -e "$new" ]]; then
        mv -- "$f" "$new"
        ((migrated++))
    fi
done
shopt -u nullglob
(( migrated > 0 )) && echo "Переименовано файлов в новый формат: $migrated"

# ===== Извлечение URL =====
mapfile -t urls < <(tail -n +2 "$CSV_FILE" | grep -oP 'https://[^"]*?\.jpg')

total=${#urls[@]}
if (( total == 0 )); then
    echo "Не удалось извлечь ни одной ссылки из '$CSV_FILE'."
    exit 1
fi

# ===== Чтение прогресса =====
start=0
if [[ -f "$PROGRESS_FILE" ]]; then
    saved=$(<"$PROGRESS_FILE")
    if [[ "$saved" =~ ^[0-9]+$ ]]; then
        start=$saved
    fi
fi

# Подсчёт ранее пропущенных
prev_missing=0
[[ -f "$MISSING_FILE" ]] && prev_missing=$(wc -l < "$MISSING_FILE")

echo "Файл CSV:        $CSV_FILE"
echo "Всего ссылок:    $total"
echo "Старт с индекса: $start"
echo "Пауза:           ${DELAY}s между запросами"
echo "Прогресс:        $PROGRESS_FILE"
echo "Лог пропусков:   $MISSING_FILE (ранее: $prev_missing)"
echo "---"

if (( start >= total )); then
    echo "Всё уже обработано. Удалите $PROGRESS_FILE, чтобы начать заново."
    exit 0
fi

# Прогресс-бар с живым счётчиком пропусков
print_progress() {
    local current=$1 total=$2 status=$3 missing=${4:-0}
    local percent=$(( current * 100 / total ))
    local width=40
    local filled=$(( percent * width / 100 ))
    local empty=$(( width - filled ))
    local bar="" i
    for ((i=0; i<filled; i++)); do bar+="█"; done
    for ((i=0; i<empty;  i++)); do bar+="░"; done
    local miss_str=""
    (( missing > 0 )) && miss_str=" пропущено: ${missing}"
    printf "\r[%s] %d/%d (%d%%)%s %s\033[K" \
        "$bar" "$current" "$total" "$percent" "$miss_str" "$status"
}

trap 'echo; echo "Прервано пользователем. Прогресс сохранён в $PROGRESS_FILE."; exit 130' INT TERM

session_missing=0

# ===== Основной цикл =====
for (( i=start; i<total; i++ )); do
    url="${urls[$i]}"
    out=$(printf "%0${PAD}d.jpg" "$i")
    total_missing=$(( prev_missing + session_missing ))

    print_progress "$i" "$total" "→ ${out}" "$total_missing"

    if [[ -s "$out" ]]; then
        echo "$((i+1))" > "$PROGRESS_FILE"
        continue
    fi

    tmp="${out}.part"

    # Качаем без -f, чтобы вручную разобрать HTTP-код.
    curl_rc=0
    http_code=$(curl -sSL \
            --max-time "$TIMEOUT" \
            --retry "$MAX_RETRIES" \
            --retry-delay 3 \
            --retry-connrefused \
            -A "$UA" \
            -o "$tmp" \
            -w "%{http_code}" \
            "$url" 2>/dev/null) || curl_rc=$?

    if (( curl_rc == 0 )) && [[ "$http_code" == "200" ]]; then
        # Успех
        mv "$tmp" "$out"
        echo "$((i+1))" > "$PROGRESS_FILE"
    elif (( curl_rc == 0 )) && [[ "$http_code" =~ ^[45] ]]; then
        # HTTP-ошибка — постер не существует, логируем и идём дальше
        rm -f "$tmp"
        printf "%s\tHTTP %s\t%s\n" "$out" "$http_code" "$url" >> "$MISSING_FILE"
        echo "$((i+1))" > "$PROGRESS_FILE"
        ((session_missing++))
        total_missing=$(( prev_missing + session_missing ))
        print_progress "$i" "$total" "✗ ${out} (HTTP ${http_code}) — пропущен" "$total_missing"
        sleep 0.3
    else
        # Сетевая ошибка / таймаут — останавливаемся
        rm -f "$tmp"
        echo
        echo
        echo "Сетевая ошибка при скачивании $out"
        echo "  URL:        $url"
        echo "  curl exit:  $curl_rc"
        echo "  HTTP code:  ${http_code:-—}"
        echo "  Прогресс сохранён ($PROGRESS_FILE = $i). Перезапустите скрипт для продолжения."
        exit 1
    fi

    sleep "$DELAY"
done

total_missing=$(( prev_missing + session_missing ))
print_progress "$total" "$total" "готово" "$total_missing"
echo
echo
echo "Готово!"
echo "Всего файлов в CSV:             $total"
echo "Пропущено за эту сессию:        $session_missing"
echo "Всего пропущено (накопительно): $total_missing"
[[ -f "$MISSING_FILE" ]] && echo "Список пропущенных:             $MISSING_FILE"