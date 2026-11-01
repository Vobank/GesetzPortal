#!/usr/bin/env bash
# Переписывание вопросов чистым запуском Claude (подписка): пустая папка, без инструментов и MCP
set -u
DIR="$1"; MODEL="$2"; OUT="$DIR/raw-$MODEL"
CLEAN="$(dirname "$DIR")/claude-clean-run"; mkdir -p "$CLEAN" "$OUT"
cd "$CLEAN"
for f in "$DIR"/rewrite-prompts/*.txt; do
  id=$(basename "$f" .txt)
  [ -s "$OUT/$id.json" ] && continue
  claude -p --model "$MODEL" --system-prompt-file "$DIR/rewrite-system.txt" --tools "" --strict-mcp-config \
    --no-session-persistence --output-format json < "$f" > "$OUT/$id.json" 2> "$OUT/$id.err"
  echo "$id exit=$?"
done
