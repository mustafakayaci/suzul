# Writes a file as notes of a run on GitHub: 50 notes for each job, 4000 characters each. python3 mac-say.py file part from name
import base64, sys
data = base64.b64encode(open(sys.argv[1], 'rb').read()).decode(); size = 4000; first = int(sys.argv[2]) * 50 + int(sys.argv[3])
for i in range(30 if sys.argv[3] == '0' else 20):
    n = first + i; s = data[n * size:(n + 1) * size]
    if s: print('::%s title=%s part %d of %d::%s' % (('notice', 'warning', 'error')[i // 10], sys.argv[4], n, -(-len(data) // size), s))
