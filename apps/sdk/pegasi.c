/* This code is licensed under the BSD 3-Clause license (see LICENSE for details) */

/*
 * The three functions a C compiler may call on its own, for a structure it copies or an
 * array it clears. An app is linked without a C library: these stand in for it. Compiled
 * with -fno-builtin, so the loops below are not turned back into calls to themselves.
 */

typedef __SIZE_TYPE__ size_t;

void *memcpy(void *restrict target, const void *restrict source, size_t count)
{
    unsigned char *to = target;
    const unsigned char *from = source;
    while (count-- > 0) {
        *to++ = *from++;
    }

    return target;
}

void *memmove(void *target, const void *source, size_t count)
{
    unsigned char *to = target;
    const unsigned char *from = source;
    if (to < from) {
        while (count-- > 0) {
            *to++ = *from++;
        }
    } else {
        while (count-- > 0) {
            to[count] = from[count];
        }
    }

    return target;
}

void *memset(void *target, int value, size_t count)
{
    unsigned char *to = target;
    while (count-- > 0) {
        *to++ = (unsigned char)value;
    }

    return target;
}
