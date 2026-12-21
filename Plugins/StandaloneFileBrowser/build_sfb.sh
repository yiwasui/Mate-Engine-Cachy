#!/bin/bash
set -e
cd "$(dirname "$0")"
mkdir -p build
GTK_CFLAGS=$(pkg-config --cflags gtk+-3.0)
GTK_LIBS=$(pkg-config --libs gtk+-3.0)
echo "cflags: $GTK_CFLAGS" | head -c 200; echo
gcc -O2 -DNDEBUG -Wall $GTK_CFLAGS dialog.c -o build/dialog $GTK_LIBS
ld -r -b binary -o build/dialog.bin.o build/dialog
gcc -O2 -Wall -Wextra -o build/library.o -c library.c -fPIC
gcc -O2 -Wall -Wextra -o build/libStandaloneFileBrowser.so build/library.o build/dialog.bin.o -shared
gcc -O2 -Wall -Wextra -o build/main main.c build/libStandaloneFileBrowser.so
ls -lh build/libStandaloneFileBrowser.so
