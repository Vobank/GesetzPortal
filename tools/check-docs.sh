#!/bin/sh
# Проверка документов (D38): ни один .md в docs/ и CLAUDE.md не удалён, не пуст и не стал резко короче.
# Повод: 04.11.2026 decisions.md ушёл в коммит пустым из-за ошибки скрипта.
#
#   sh tools/check-docs.sh          — то, что войдёт в коммит (индекс), против HEAD; так вызывает .githooks/pre-commit
#   sh tools/check-docs.sh A B      — коммит B против коммита A (так вызывает GitHub Actions)
#
# Ошибка, если документ: удалён (переименование считается удалением), пуст, или был не меньше 2000 байт и стал
# короче 70 % прежнего размера. Если сокращение задумано: GESETZPORTAL_ALLOW_DOC_SHRINK=1 git commit ...
set -u

if [ "${GESETZPORTAL_ALLOW_DOC_SHRINK:-}" = "1" ]; then
    echo "check-docs: проверка пропущена (GESETZPORTAL_ALLOW_DOC_SHRINK=1)"
    exit 0
fi

MIN_PERCENT=70
MIN_SIZE=2000

if [ $# -eq 2 ]; then
    base=$1
    target="$2:"
    list=$(git -c core.quotepath=off diff --no-renames --name-status "$1" "$2" -- 'docs/*.md' CLAUDE.md) || exit 2
else
    git rev-parse --verify -q HEAD >/dev/null || exit 0      # первый коммит — сравнивать не с чем
    base=HEAD
    target=":"
    list=$(git -c core.quotepath=off diff --cached --no-renames --name-status HEAD -- 'docs/*.md' CLAUDE.md) || exit 2
fi

tab=$(printf '\t')
errors=$(
    while IFS="$tab" read -r status path; do
        [ -z "$status" ] && continue
        case "$status" in
            D)
                echo "  удалён: $path"
                ;;
            A|M)
                new=$(git cat-file -s "$target$path")
                if [ "$new" -eq 0 ]; then
                    echo "  пустой: $path"
                elif [ "$status" = M ]; then
                    old=$(git cat-file -s "$base:$path")
                    if [ "$old" -ge "$MIN_SIZE" ] && [ $((new * 100)) -lt $((old * MIN_PERCENT)) ]; then
                        echo "  резко короче: $path — было $old байт, стало $new ($((new * 100 / old)) %)"
                    fi
                fi
                ;;
        esac
    done <<LIST
$list
LIST
)

if [ -n "$errors" ]; then
    echo "check-docs: документы повреждены или сильно сокращены:"
    echo "$errors"
    echo "Если так и задумано: GESETZPORTAL_ALLOW_DOC_SHRINK=1 git commit ..."
    exit 1
fi
exit 0
