/* This code is licensed under the BSD 3-Clause license (see LICENSE for details) */

/*
 * The part of an app's runtime that cannot be C#: where a call from the system finds its
 * stack. Compiled C# has two. Its structs and what a "stackalloc" makes are on
 * WebAssembly's own. Its references, such as the one inside a span, are on a second one,
 * kept apart for a collector to find them there, and every function is given the top of
 * it. An exported function has no caller to get it from: it asks here. The .NET runtime
 * does this in a few hundred kilobytes, for the threads and the collector an app does not
 * have.
 *
 * That second stack starts after the app's data and grows up, to the end of the app's
 * memory: past it, the module traps.
 */

/* The first byte after the module's data and WebAssembly's own stack: the linker sets it. */
extern unsigned char __heap_base;

/* Where the next call from the system starts its frames. 0 until the first one. */
static void *s_top;

/*
 * Compiled code reads it after a call, to know if an exception is on its way. None ever is:
 * a constant, so the compiler drops the test.
 */
const _Thread_local int RhpExceptionThrown = 0;

/* An exported function starts: the top of the stack, where it keeps the value to give back. */
static void *enter(unsigned alignment)
{
    void *saved = s_top != 0 ? s_top : (void *)&__heap_base;
    unsigned long top = (unsigned long)saved;
    if (alignment != 0) {
        top = (top + alignment - 1) & ~(unsigned long)(alignment - 1);
    }

    *(void **)top = saved;
    return (void *)top;
}

void *RhpReversePInvoke(unsigned alignment)
{
    return enter(alignment);
}

void *RhpReversePInvokeAndPushSparseVirtualUnwindFrame(unsigned alignment, void *table, unsigned index)
{
    /* The table belongs to exceptions: unused. */
    (void)table;
    (void)index;
    return enter(alignment);
}

/* An exported function returns. */
void RhpReversePInvokeReturn(void **frame)
{
    s_top = *frame;
}

void RhpReversePInvokeReturnAndPopSparseVirtualUnwindFrame(void **frame)
{
    s_top = *frame;
}

/*
 * Around a call to the system: if the system calls a function of the app before it returns,
 * that one starts above the caller's frames.
 */
void RhpPInvoke(void *top)
{
    s_top = top;
}

void RhpPInvokeReturn(void *top)
{
    (void)top;
}

/*
 * After a call to a function of this file, compiled code asks whether a collector wants the
 * thread to wait, and calls this if so. There is no collector: it never does.
 */
const unsigned RhpTrapThreads = 0;

void RhpGcPoll(void *top)
{
    (void)top;
}

/* Stops the app: the instruction that traps. */
_Noreturn void app_trap(void)
{
    __builtin_trap();
}

/*
 * What LLVM calls for a copy or a fill it did not expand: a "stackalloc" is cleared by
 * memset. Eight bytes at a time, then the rest: WebAssembly reads and writes at any address.
 * Compiled with -fno-builtin, so the loops below are not turned back into calls to
 * themselves.
 */

typedef __SIZE_TYPE__ size_t;
typedef unsigned long long __attribute__((may_alias, aligned(1))) wide;

void *memset(void *target, int value, size_t count)
{
    unsigned char *to = target;
    wide pattern = (unsigned char)value * 0x0101010101010101ULL;
    for (; count >= sizeof(wide); count -= sizeof(wide), to += sizeof(wide)) {
        *(wide *)to = pattern;
    }

    while (count-- > 0) {
        *to++ = (unsigned char)value;
    }

    return target;
}

void *memmove(void *target, const void *source, size_t count)
{
    unsigned char *to = target;
    const unsigned char *from = source;
    if (to < from) {
        for (; count >= sizeof(wide); count -= sizeof(wide), to += sizeof(wide), from += sizeof(wide)) {
            *(wide *)to = *(const wide *)from;
        }

        while (count-- > 0) {
            *to++ = *from++;
        }
    } else {
        while (count >= sizeof(wide)) {
            count -= sizeof(wide);
            *(wide *)(to + count) = *(const wide *)(from + count);
        }

        while (count-- > 0) {
            to[count] = from[count];
        }
    }

    return target;
}

void *memcpy(void *restrict target, const void *restrict source, size_t count)
{
    return memmove(target, source, count);
}
