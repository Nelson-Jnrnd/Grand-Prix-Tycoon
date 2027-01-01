"""Driver skills estimated from real results. See METHOD.md. Needs numpy."""
import os

os.environ.setdefault('OMP_NUM_THREADS', '1')       # four processes with four threads each are ten times slower than with one
os.environ.setdefault('OPENBLAS_NUM_THREADS', '1')
