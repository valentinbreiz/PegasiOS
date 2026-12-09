/* This code is licensed under the BSD 3-Clause license (see LICENSE for details) */

/*
 * What PegasiOS gives the code of an app.
 *
 * An app's code is a WebAssembly module. It draws nothing and never runs on its own: the
 * system draws the app's layout file, then calls the functions the module exports. "start"
 * runs once, when the app is loaded; a layout's event runs the function it names
 * (onClick="endTask" runs the one exported as "endTask"); a timer runs the one app_every
 * was given. Each takes nothing, returns nothing, and should return soon: the phone waits
 * for it.
 *
 * The module reaches nothing but the functions below, each in an interface. Every app has
 * "app". The others are the system's: an app gets the ones its package.xml names, with a
 * <Uses interface="..." /> each, and a module that imports from another one is not loaded.
 *
 * A text is an address and a length in bytes, in UTF-8, with no ending zero. An element of
 * the layout is a number app_find gives. A call the system cannot make sense of (an address
 * outside the app's memory, a number that is no element, a property an element does not
 * have) stops the app, with the reason on its screen and in the log.
 *
 * The app's memory is 64 KiB, given by the system (import "app" "memory"). It does not grow.
 */

#ifndef PEGASI_H
#define PEGASI_H

#define PEGASI_IMPORT(interface, name) __attribute__((import_module(interface), import_name(name)))
#define PEGASI_EXPORT(name) __attribute__((export_name(name)))

/* --- app: the app's own screen ------------------------------------------------------ */

/* The element with that id in the layout. An id the layout does not have stops the app. */
PEGASI_IMPORT("app", "find") int app_find(const char *id, int length);

/* What a Label or a Button says, or the value on the right of a Row. */
PEGASI_IMPORT("app", "set_text") void app_set_text(int element, const char *text, int length);

/*
 * The rows of a ListBox, one on each line of the text ('\n' between two rows). In a row, a
 * tab separates the title, on the left, from the detail, on the right. It clears the
 * selection.
 */
PEGASI_IMPORT("app", "set_items") void app_set_items(int element, const char *items, int length);

/* The row selected in a ListBox, from 0, or -1 for none. */
PEGASI_IMPORT("app", "selected_index") int app_selected_index(int element);

/* Selects a row of a ListBox, or none with -1. It raises no event. */
PEGASI_IMPORT("app", "select") void app_select(int element, int index);

/*
 * Runs the function the module exports under that name every that many milliseconds, the
 * first time one period from now, while the app is on the screen.
 */
PEGASI_IMPORT("app", "every") void app_every(int milliseconds, const char *function, int length);

/* Writes a line to the system's log, after the app's name. */
PEGASI_IMPORT("app", "log") void app_log(const char *text, int length);

/* --- system ------------------------------------------------------------------------- */

/* Milliseconds since the phone started. */
PEGASI_IMPORT("system", "uptime") int system_uptime(void);

/* --- memory: the page allocator and the collector ----------------------------------- */

PEGASI_IMPORT("memory", "total_pages") int memory_total_pages(void);
PEGASI_IMPORT("memory", "free_pages") int memory_free_pages(void);

/* The size of a page, in bytes. */
PEGASI_IMPORT("memory", "page_size") int memory_page_size(void);

/* The garbage collections so far. */
PEGASI_IMPORT("memory", "collections") int memory_collections(void);

/* --- processes: what the phone runs ------------------------------------------------- */

/*
 * The processes are the shell and each app whose code is loaded. All run on the system's
 * one loop, which counts the time it spends in each. The times are in milliseconds and only
 * grow: a share of the CPU is how much a process's time grew between two reads, over how
 * much processes_clock did.
 */

/* In processes_flags. */
#define PROCESS_APP 1     /* an app, which has a screen and can be ended */
#define PROCESS_RUNNING 2 /* it runs now; an app without it waits where it was */

/* From processes_end and processes_switch_to. */
#define PROCESS_DONE 0           /* done */
#define PROCESS_NOT_FOUND 1      /* no process has that id any more */
#define PROCESS_PART_OF_SYSTEM 2 /* the process has no screen and runs as long as the phone */

PEGASI_IMPORT("processes", "clock") int processes_clock(void);
PEGASI_IMPORT("processes", "count") int processes_count(void);

/* The id of a process by its place in the list, from 0; 0 past the last one. */
PEGASI_IMPORT("processes", "id") int processes_id(int index);

/* Writes the name of a process into a buffer, and returns its length in bytes. */
PEGASI_IMPORT("processes", "name") int processes_name(int id, char *buffer, int capacity);

PEGASI_IMPORT("processes", "flags") int processes_flags(int id);
PEGASI_IMPORT("processes", "cpu_time") int processes_cpu_time(int id);

/* Ends an app. An app that ends itself goes once its function has returned. */
PEGASI_IMPORT("processes", "end") int processes_end(int id);

/* Shows an app's screen. */
PEGASI_IMPORT("processes", "switch_to") int processes_switch_to(int id);

/* How many threads the kernel has. */
PEGASI_IMPORT("processes", "thread_count") int processes_thread_count(void);

#endif
