import sys
import warnings

# Upozorneni knihoven o zastaralych algoritmech (napr. DSA) jdou na chybovy vystup a aplikace by je
# ukazala v hlaseni o chybe. Uzivateli nic uzitecneho nerikaji.
warnings.filterwarnings('ignore', category=DeprecationWarning)
try:
    from cryptography.utils import CryptographyDeprecationWarning
    warnings.filterwarnings('ignore', category=CryptographyDeprecationWarning)
except ImportError:
    pass

for _stream_name in ('stdout', 'stderr'):
    _stream = getattr(sys, _stream_name, None)
    if _stream is not None and hasattr(_stream, 'reconfigure'):
        try:
            _stream.reconfigure(encoding='utf-8')
        except Exception:
            pass

if len(sys.argv) > 1 and sys.argv[1] == 'podepisovac-pole':
    from pole_pdf import main as _pole_main
    sys.exit(_pole_main(sys.argv[2:]))

import pyhanko_patch
pyhanko_patch.apply()
pyhanko_patch.apply_eutl()
pyhanko_patch.apply_rotace()

from pyhanko.cli import launch
if __name__ == '__main__':
    launch()
