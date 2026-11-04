"""Описания картинок (alt-тексты) из PDF BAMF в порядке структуры документа, с номером страницы (E2).

  python tools/einbtest/bamf-alts.py <bamf.pdf> <bamf-alts.json>      (нужен pypdf: pip install pypdf==5.1.0)

PDF BAMF размечен для программ чтения с экрана: у каждой картинки (герб, флаг, карта, фото, бюллетень) есть описание
словами. Их показываем вместо картинок, пока юрист не ответит про картинки (Q24).
"""
import sys, json
from pypdf import PdfReader
from pypdf.generic import IndirectObject, ArrayObject, DictionaryObject

r = PdfReader(sys.argv[1])
page_index = {p.indirect_reference.idnum: i + 1 for i, p in enumerate(r.pages)}
root = r.trailer['/Root']['/StructTreeRoot']
out = []
NUL = chr(0)


def text_of(value):
    """Строка PDF: байты в кодировке PDFDocEncoding (для немецких букв совпадает с latin-1) или Unicode."""
    raw = getattr(value, 'original_bytes', None)
    if isinstance(raw, bytes) and not raw.startswith(b'\xfe\xff'):
        return raw.decode('latin-1')
    return str(value)


def walk(node, page=None):
    if isinstance(node, IndirectObject):
        node = node.get_object()
    if isinstance(node, ArrayObject):
        for k in node:
            walk(k, page)
        return
    if not isinstance(node, DictionaryObject):
        return
    pg = node.get('/Pg')
    if pg is not None:
        page = page_index.get(pg.idnum, page)
    if '/Alt' in node:
        out.append({'page': page, 'type': str(node.get('/S')), 'alt': text_of(node['/Alt']).replace(NUL, '').strip()})
    k = node.get('/K')
    if k is not None:
        walk(k, page)


walk(root.get('/K'))
json.dump(out, open(sys.argv[2], 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
print(len(out))
