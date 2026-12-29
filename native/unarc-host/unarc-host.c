/* 32-bit host around the repack's unarc.dll (FreeArcExtract, cdecl, NULL-terminated args).
 *
 * The setup.exe of an Inno Setup + FreeArc repack embeds unarc.dll (32-bit) and its codec
 * helpers.  unarc.dll does the whole extraction of one .bin archive (every compression chain,
 * CRC checks) with a single call.  This host needs to:
 *   - load unarc.dll from the tools folder and run from that folder (arc.ini, rzw.exe, ...),
 *   - create the "Init_MapFile_" shared memory that the cls-srep proxy DLL reads to learn its
 *     "Global\" prefix (the repack's installer normally creates it),
 *   - print progress lines on stdout for the installer program:
 *       "read <mb> <total_mb> <write_mb>"
 *       "write <mb> <total_mb> <write_mb>"
 *       "file <name>"
 *       "error <code> <text>"
 *       "result <code>"
 *
 * usage: unarc-host-x86.exe <tools_dir> <x|t|l> <archive> [extra unarc options...]
 */
#include <windows.h>
#include <stdio.h>
#include <string.h>

static int g_read = -1, g_write = -1, g_total = -1;
static HANDLE g_init_map = NULL;

static int __stdcall on_event(char *what, int n1, int n2, char *str) {
    if (strcmp(what, "read") == 0) {
        if (n1 != g_read) {
            g_read = n1; g_total = n2;
            printf("read %d %d %d\n", g_read, g_total, g_write);
            fflush(stdout);
        }
        return 0;
    }
    if (strcmp(what, "write") == 0) {
        if (n1 != g_write) {
            g_write = n1;
            printf("write %d %d %d\n", g_read, g_total, g_write);
            fflush(stdout);
        }
        return 0;
    }
    if (strcmp(what, "filename") == 0) {
        printf("file %s\n", str ? str : "");
        fflush(stdout);
        return 0;
    }
    if (strcmp(what, "overwrite?") == 0) return 'y';
    if (strcmp(what, "password?") == 0) return 'n';
    if (strcmp(what, "error") == 0) {
        printf("error %d %s\n", n1, str ? str : "");
        fflush(stdout);
        return 0;
    }
    return 0;
}

/* The cls-srep proxy DLL reads the shared-memory name prefix from a mapping called
   "Init_MapFile_".  The helper creates "Global\Read_MapFile_..." only when the proxy asks
   for that prefix; without this mapping the proxy looks in the local namespace and fails. */
static void provide_cls_proxy_init(void) {
    HANDLE h = CreateFileMappingA(INVALID_HANDLE_VALUE, NULL, PAGE_READWRITE, 0, 256, "Init_MapFile_");
    if (h) {
        void *v = MapViewOfFile(h, FILE_MAP_ALL_ACCESS, 0, 0, 256);
        if (v) {
            memcpy(v, "Global\\", 8);
            UnmapViewOfFile(v);
        }
        g_init_map = h;
    }
}

typedef int (__cdecl *extract_fn)(void *cb, char *a1, char *a2, char *a3, char *a4, char *a5,
                                  char *a6, char *a7, char *a8, char *a9, char *a10);

int main(int argc, char **argv) {
    char dll_path[4096];
    HMODULE h;
    extract_fn fn;
    char *p[10];
    int k = 0, i, rc;
    if (argc < 4) {
        fprintf(stderr, "usage: unarc-host-x86.exe <tools_dir> <command> <archive> [extra args...]\n");
        return 2;
    }
    snprintf(dll_path, sizeof(dll_path), "%s\\unarc.dll", argv[1]);
    SetCurrentDirectoryA(argv[1]);
    h = LoadLibraryA(dll_path);
    if (!h) {
        fprintf(stderr, "cannot load %s (error %lu)\n", dll_path, (unsigned long)GetLastError());
        return 2;
    }
    fn = (extract_fn)GetProcAddress(h, "FreeArcExtract");
    if (!fn) { fprintf(stderr, "FreeArcExtract not found in unarc.dll\n"); return 2; }
    provide_cls_proxy_init();
    for (i = 0; i < 10; i++) p[i] = "";
    p[k++] = argv[2];
    for (i = 4; i < argc && k < 8; i++) p[k++] = argv[i];
    p[k++] = "--";
    p[k++] = argv[3];
    rc = fn((void *)&on_event, p[0], p[1], p[2], p[3], p[4], p[5], p[6], p[7], p[8], p[9]);
    printf("result %d\n", rc);
    fflush(stdout);
    return rc == 0 ? 0 : 1;
}
