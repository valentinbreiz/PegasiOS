/* This code is licensed under the BSD 3-Clause license (see LICENSE for details) */

/*
 * Task Manager: the phone's processes and their share of the CPU, its memory and its up
 * time. It ends an app, or shows one. The screen is TaskManager.xml; this file fills it,
 * once a second, and answers its buttons.
 *
 * The system gives times that only grow: a share of the CPU is how much a process's time
 * grew since the previous sample, over how much the clock did.
 */

#include "pegasi.h"

#define MAX_PROCESSES 16
#define NAME_CAPACITY 32
#define REFRESH_MS 1000

/* Shares are measured over this long at least: over less, one call weighs too much. */
#define SHORTEST_SAMPLE_MS 250

/* A text being written into a buffer: what does not fit is dropped. */
typedef struct {
    char *data;
    int capacity;
    int length;
} text;

/* A process as the list shows it. */
typedef struct {
    int id;
    int flags;
    unsigned cpu_time;
    int share; /* of the CPU, in thousandths; -1 until it was sampled twice */
    char name[NAME_CAPACITY];
    int name_length;
} process;

/* The elements of the layout. */
static int s_cpu;
static int s_memory;
static int s_uptime;
static int s_threads;
static int s_collections;
static int s_list;
static int s_status;

/* The rows of the list, in their order: the apps, then the system's processes. */
static process s_rows[MAX_PROCESSES];
static int s_row_count;

/* The last sample the shares were measured at: each process's time and share then. */
static int s_sampled_ids[MAX_PROCESSES];
static unsigned s_sampled_times[MAX_PROCESSES];
static int s_sampled_shares[MAX_PROCESSES];
static int s_sampled_count;
static unsigned s_sampled_clock;

/* How many processes the log was last told of. */
static int s_logged_count;

static char s_items[MAX_PROCESSES * 96];
static char s_line[160];

/* --- writing texts ------------------------------------------------------------------ */

static void text_start(text *t, char *data, int capacity)
{
    t->data = data;
    t->capacity = capacity;
    t->length = 0;
}

static void put_bytes(text *t, const char *bytes, int length)
{
    for (int i = 0; i < length && t->length < t->capacity; i++) {
        t->data[t->length++] = bytes[i];
    }
}

static void put(text *t, const char *string)
{
    while (*string != 0 && t->length < t->capacity) {
        t->data[t->length++] = *string++;
    }
}

static void put_number(text *t, unsigned value)
{
    char digits[10];
    int count = 0;
    do {
        digits[count++] = (char)('0' + value % 10);
        value /= 10;
    } while (value != 0);

    while (count > 0) {
        put_bytes(t, &digits[--count], 1);
    }
}

static void put_two_digits(text *t, unsigned value)
{
    put_number(t, value / 10 % 10);
    put_number(t, value % 10);
}

/* A share in thousandths as a percentage, with one decimal under 10: "0.4%", "12%". */
static void put_percent(text *t, unsigned thousandths)
{
    put_number(t, thousandths / 10);
    if (thousandths < 100) {
        put(t, ".");
        put_number(t, thousandths % 10);
    }

    put(t, "%");
}

/* Hours, minutes and seconds: "0:01:05". */
static void put_clock(text *t, unsigned seconds)
{
    put_number(t, seconds / 3600);
    put(t, ":");
    put_two_digits(t, seconds / 60 % 60);
    put(t, ":");
    put_two_digits(t, seconds % 60);
}

static void put_name(text *t, const process *row)
{
    put_bytes(t, row->name, row->name_length);
}

static void set_text(int element, const text *t)
{
    app_set_text(element, t->data, t->length);
}

/* --- the sample --------------------------------------------------------------------- */

/*
 * A process's share of the CPU: how much its time grew since the last sample, over the time
 * elapsed. With no time elapsed to measure over, the share it had at that sample. -1 for a
 * process the last sample did not have.
 */
static int share_of(int id, unsigned cpu_time, unsigned elapsed)
{
    for (int i = 0; i < s_sampled_count; i++) {
        if (s_sampled_ids[i] != id) {
            continue;
        }

        if (elapsed == 0) {
            return s_sampled_shares[i];
        }

        unsigned share = (cpu_time - s_sampled_times[i]) * 1000 / elapsed;
        return share > 1000 ? 1000 : (int)share;
    }

    return -1;
}

/* Reads the processes into the rows: the apps, then the others. */
static void sample(void)
{
    /* A refresh right after another (a button's) reads the list again and keeps the shares. */
    unsigned clock = (unsigned)processes_clock();
    unsigned elapsed = clock - s_sampled_clock;
    int measure = s_sampled_count == 0 || elapsed >= SHORTEST_SAMPLE_MS;
    if (!measure) {
        elapsed = 0;
    }

    int count = processes_count();

    s_row_count = 0;
    for (int apps = 1; apps >= 0; apps--) {
        for (int i = 0; i < count && s_row_count < MAX_PROCESSES; i++) {
            int id = processes_id(i);
            int flags = processes_flags(id);
            if (id == 0 || ((flags & PROCESS_APP) != 0) != apps) {
                continue;
            }

            process *row = &s_rows[s_row_count++];
            row->id = id;
            row->flags = flags;
            row->cpu_time = (unsigned)processes_cpu_time(id);
            row->share = share_of(id, row->cpu_time, elapsed);
            row->name_length = processes_name(id, row->name, NAME_CAPACITY);
        }
    }

    if (s_row_count != s_logged_count) {
        /* A process started or ended: worth a line in the log. */
        text line;
        text_start(&line, s_line, (int)sizeof(s_line));
        put_number(&line, (unsigned)s_row_count);
        put(&line, " processes");
        app_log(line.data, line.length);
        s_logged_count = s_row_count;
    }

    if (!measure) {
        return;
    }

    for (int i = 0; i < s_row_count; i++) {
        s_sampled_ids[i] = s_rows[i].id;
        s_sampled_times[i] = s_rows[i].cpu_time;
        s_sampled_shares[i] = s_rows[i].share;
    }

    s_sampled_count = s_row_count;
    s_sampled_clock = clock;
}

/* --- the screen --------------------------------------------------------------------- */

/* The row selected in the list, or 0 for none. */
static const process *selected_row(void)
{
    int index = app_selected_index(s_list);
    return index >= 0 && index < s_row_count ? &s_rows[index] : 0;
}

/* The list from the rows. The process that was selected stays selected. */
static void show_list(int selected_id)
{
    text items;
    text_start(&items, s_items, (int)sizeof(s_items));

    for (int i = 0; i < s_row_count; i++) {
        const process *row = &s_rows[i];
        if (i > 0) {
            put(&items, "\n");
        }

        put_name(&items, row);
        put(&items, "\t");
        put(&items, (row->flags & PROCESS_RUNNING) != 0 ? "Running" : "Suspended");
        if (row->share >= 0) {
            put(&items, "  ");
            put_percent(&items, (unsigned)row->share);
        }

        put(&items, "  ");
        put_clock(&items, row->cpu_time / 1000);
    }

    app_set_items(s_list, items.data, items.length);

    for (int i = 0; i < s_row_count; i++) {
        if (s_rows[i].id == selected_id) {
            app_select(s_list, i);
        }
    }
}

/* The figures of the card. */
static void show_figures(void)
{
    text line;

    /* Every process runs on the one loop: their shares make the CPU's. */
    int cpu = -1;
    for (int i = 0; i < s_row_count; i++) {
        if (s_rows[i].share >= 0) {
            cpu = (cpu < 0 ? 0 : cpu) + s_rows[i].share;
        }
    }

    text_start(&line, s_line, (int)sizeof(s_line));
    if (cpu >= 0) {
        put_percent(&line, cpu > 1000 ? 1000u : (unsigned)cpu);
    }

    set_text(s_cpu, &line);

    /* In kilobytes first: the bytes of a few gigabytes do not fit 32 bits. */
    unsigned total = (unsigned)memory_total_pages();
    unsigned used = total - (unsigned)memory_free_pages();
    unsigned page_kilobytes = (unsigned)memory_page_size() / 1024;
    text_start(&line, s_line, (int)sizeof(s_line));
    put_number(&line, used * page_kilobytes / 1024);
    put(&line, " MB of ");
    put_number(&line, total * page_kilobytes / 1024);
    put(&line, " MB");
    set_text(s_memory, &line);

    text_start(&line, s_line, (int)sizeof(s_line));
    put_clock(&line, (unsigned)system_uptime() / 1000);
    set_text(s_uptime, &line);

    text_start(&line, s_line, (int)sizeof(s_line));
    put_number(&line, (unsigned)processes_thread_count());
    set_text(s_threads, &line);

    text_start(&line, s_line, (int)sizeof(s_line));
    put_number(&line, (unsigned)memory_collections());
    set_text(s_collections, &line);
}

/* The status line: a process's name, then what became of it. */
static void tell(const process *row, const char *what)
{
    text line;
    text_start(&line, s_line, (int)sizeof(s_line));
    if (row != 0) {
        put_name(&line, row);
    }

    put(&line, what);
    set_text(s_status, &line);
}

/* A line in the system's log: what is asked, and of which process. */
static void log_request(const char *what, const process *row)
{
    text line;
    text_start(&line, s_line, (int)sizeof(s_line));
    put(&line, what);
    put_name(&line, row);
    app_log(line.data, line.length);
}

/* --- what the system calls ---------------------------------------------------------- */

PEGASI_EXPORT("refresh") void refresh(void)
{
    const process *selected = selected_row();
    int selected_id = selected != 0 ? selected->id : 0;

    sample();
    show_list(selected_id);
    show_figures();
}

PEGASI_EXPORT("select") void select(void)
{
    const process *row = selected_row();
    if (row == 0) {
        return;
    }

    tell(row, (row->flags & PROCESS_APP) != 0 ? " selected." : " is part of the system.");
}

PEGASI_EXPORT("endTask") void end_task(void)
{
    const process *row = selected_row();
    if (row == 0) {
        tell(0, "Select an app in the list first.");
        return;
    }

    log_request("end ", row);
    switch (processes_end(row->id)) {
    case PROCESS_DONE:
        tell(row, " ended.");
        break;
    case PROCESS_PART_OF_SYSTEM:
        tell(row, " runs as long as the phone.");
        return;
    default:
        tell(row, " is already gone.");
        break;
    }

    /* The list without it, now and not at the next second. */
    refresh();
}

PEGASI_EXPORT("switchTo") void switch_to(void)
{
    const process *row = selected_row();
    if (row == 0) {
        tell(0, "Select an app in the list first.");
        return;
    }

    log_request("switch to ", row);
    switch (processes_switch_to(row->id)) {
    case PROCESS_DONE:
        break;
    case PROCESS_PART_OF_SYSTEM:
        tell(row, " has no screen.");
        break;
    default:
        tell(row, " is already gone.");
        refresh();
        break;
    }
}

PEGASI_EXPORT("start") void start(void)
{
    s_cpu = app_find("cpu", 3);
    s_memory = app_find("memory", 6);
    s_uptime = app_find("uptime", 6);
    s_threads = app_find("threads", 7);
    s_collections = app_find("collections", 11);
    s_list = app_find("processes", 9);
    s_status = app_find("status", 6);

    tell(0, "Tap a process to select it.");
    refresh();
    app_every(REFRESH_MS, "refresh", 7);
}
