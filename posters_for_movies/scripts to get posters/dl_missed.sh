#!/bin/bash
# Скачивание постеров по ссылкам из missed_links.txt.
# Формат строки во входном файле: <индекс_без_расширения><TAB><URL>
# Например:   020<TAB>https://example.com/poster.jpg
# Имена сохраняемых файлов: <индекс>.jpg (например 020.jpg).
# Использование: ./dl_missed.sh [путь_к_файлу_ссылок]

set -u

# ===== Настройки =====
INPUT_FILE="${1:-missed_links.txt}"
PROGRESS_FILE="progress_missed.log"
MISSING_FILE="missing_links.txt"   # для ссылок, которые не скачались
DELAY=2
MAX_RETRIES=5
TIMEOUT=30
UA="Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0 Safari/537.36"
# =====================

if [[ ! -f "$INPUT_FILE" ]]; then
    echo "Ошибка: файл '$INPUT_FILE' не найден."
    exit 1
fi

if ! command -v curl >/dev/null 2>&1; then
    echo "Ошибка: не установлен curl. Установите: sudo apt install curl"
    exit 1
fi

# ===== Читаем входной файл =====
declare -a names urls
while IFS=$'\t' read -r name url _; do
    [[ -z "$name" || -z "$url" ]] && continue
    [[ "$name" =~ ^# ]] && continue          # пропускаем комментарии
    names+=("$name")
    urls+=("$url")
done < "$INPUT_FILE"

total=${#urls[@]}
if (( total == 0 )); then
    echo "Не удалось прочитать ни одной ссылки из '$INPUT_FILE'."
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

prev_missing=0
[[ -f "$MISSING_FILE" ]] && prev_missing=$(wc -l < "$MISSING_FILE")

echo "Файл ссылок:     $INPUT_FILE"
echo "Всего ссылок:    $total"
echo "Старт с записи:  $start"
echo "Пауза:           ${DELAY}s между запросами"
echo "Прогресс:        $PROGRESS_FILE"
echo "Лог пропусков:   $MISSING_FILE (ранее: $prev_missing)"
echo "---"

if (( start >= total )); then
    echo "Всё уже обработано. Удалите $PROGRESS_FILE, чтобы начать заново."
    exit 0
fi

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
    name="${names[$i]}"
    url="${urls[$i]}"
    out="${name}.jpg"
    total_missing=$(( prev_missing + session_missing ))

    print_progress "$i" "$total" "→ ${out}" "$total_missing"

    if [[ -s "$out" ]]; then
        echo "$((i+1))" > "$PROGRESS_FILE"
        continue
    fi

    tmp="${out}.part"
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
        mv "$tmp" "$out"
        echo "$((i+1))" > "$PROGRESS_FILE"
    elif (( curl_rc == 0 )) && [[ "$http_code" =~ ^[45] ]]; then
        rm -f "$tmp"
        printf "%s\t%s\n" "$name" "$url" >> "$MISSING_FILE"
        echo "$((i+1))" > "$PROGRESS_FILE"
        ((session_missing++))
        total_missing=$(( prev_missing + session_missing ))
        print_progress "$i" "$total" "✗ ${out} (HTTP ${http_code}) — пропущен" "$total_missing"
        sleep 0.3
    else
        rm -f "$tmp"
        echo
        echo
        echo "Сетевая ошибка при скачивании $out"
        echo "  URL:        $url"
        echo "  curl exit:  $curl_rc"
        echo "  HTTP code:  ${http_code:-—}"
        echo "  Прогресс сохранён ($PROGRESS_FILE = $i). Перезапустите для продолжения."
        exit 1
    fi

    sleep "$DELAY"
done

total_missing=$(( prev_missing + session_missing ))
print_progress "$total" "$total" "готово" "$total_missing"
echo
echo
echo "Готово!"
echo "Всего записей:                  $total"
echo "Пропущено за сессию:            $session_missing"
echo "Всего пропущено (накопительно): $total_missing"
[[ -f "$MISSING_FILE" ]] && echo "Список пропущенных:             $MISSING_FILE"