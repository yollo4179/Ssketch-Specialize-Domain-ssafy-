"""Prevent the domain model from regaining transport/application dependencies."""
from pathlib import Path
import re
import sys

root = Path(__file__).resolve().parents[1] / 'Server' / 'Model'
forbidden = re.compile(r'^\s*#\s*include\s*[<"](?:Handler|Session|Application|Packets)[/\\]', re.M)
violations = []
for path in sorted(root.rglob('*')):
    if path.suffix in {'.h', '.cpp'}:
        for number, line in enumerate(path.read_text(encoding='utf-8', errors='replace').splitlines(), 1):
            if forbidden.search(line):
                violations.append(f'{path.relative_to(root)}:{number}: {line.strip()}')
if violations:
    print('\n'.join(violations))
    sys.exit(1)
print('PASS Model has no Handler, Session, Application, or Packets includes')
