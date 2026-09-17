"""Keep application orchestration and outgoing notification code independent of Handler."""
from pathlib import Path
import re
import sys

root = Path(__file__).resolve().parents[1] / 'Server'
violations = []
for directory in ['Application', 'Network/Notifications', 'Network/Packet']:
    for path in (root / directory).rglob('*'):
        if path.suffix not in {'.h', '.cpp'}:
            continue
        for line_no, line in enumerate(path.read_text(encoding='utf-8').splitlines(), 1):
            if re.search(r'#\s*include\s*[<"]Handler[/\\]|\b\w+Handler::', line):
                violations.append(f'{path.relative_to(root)}:{line_no}: {line.strip()}')
for name in ['GameLoop', 'Evaluation']:
    for suffix in ['h', 'cpp']:
        path = root / f'Handler/{name}/{name}Handler.{suffix}'
        if re.search(r'Broadcast|PacketUtils::Send|\.Send\(', path.read_text(encoding='utf-8')):
            violations.append(f'{path.relative_to(root)} still owns outgoing notification code')
if violations:
    print('\n'.join(violations))
    sys.exit(1)
print('PASS outbound/application layers have no Handler dependencies; game-loop/evaluation handlers are inbound-only')
