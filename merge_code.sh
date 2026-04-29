#!/bin/bash

# Имя итогового файла
OUTPUT_FILE="merged_config_and_code.txt"

# Удаляем старый файл, если он существует, чтобы не дописывать в него заново
if [ -f "$OUTPUT_FILE" ]; then
    rm "$OUTPUT_FILE"
fi

echo "Начинаем сборку .cs, .conf, .yaml и .yml файлов..."
echo

# Используем команду find для рекурсивного поиска файлов с нужными расширениями.
# Конструкция -print0 и read -d '' гарантирует, что пути с пробелами обработаются корректно.
find . -type f \( -name "*.cs" -o -name "*.conf" -o -name "*.yaml" -o -name "*.yml" \) -print0 | while IFS= read -r -d '' file; do
    
    # Извлекаем только имя файла из полного пути
    filename=$(basename "$file")
    
    echo "Обработка: $filename"
    
    # Записываем заголовок в итоговый документ
    echo "// ========================================================" >> "$OUTPUT_FILE"
    echo "// Файл: $filename" >> "$OUTPUT_FILE"
    echo "// Путь: $file" >> "$OUTPUT_FILE"
    echo "// ========================================================" >> "$OUTPUT_FILE"
    echo "" >> "$OUTPUT_FILE"
    
    # Добавляем содержимое текущего файла
    cat "$file" >> "$OUTPUT_FILE"
    
    # Добавляем пустые строки для отступа
    echo "" >> "$OUTPUT_FILE"
    echo "" >> "$OUTPUT_FILE"
done

echo ""
echo "Готово! Все файлы успешно собраны в $OUTPUT_FILE"
