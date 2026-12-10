#ifndef TAP_H
#define TAP_H

#include "ring_buffer.h"

#include <atomic>
#include <cstdint>
#include <thread>

// The recorder's tap (adr-0016): a dormant copy of every chunk entering the
// main ring, on the ring's producer thread. Disarmed, Write costs one relaxed
// load. Armed, it copies without a lock, an allocation or a blocking call.
// When its buffer is full it keeps what it holds, sets the sticky tap-overflow
// flag and takes nothing more until the next Arm, so what drains is always a
// gapless prefix of the armed span. Read the flags after the last drain.
//
// Producer: whoever writes the main ring (capture thread, or the push caller).
// Consumer: one thread at a time calling Arm, Disarm, Clear and Drain; Arm and
// Clear must not overlap a Drain, Disarm may.
class Tap {
public:
    static constexpr uint32_t kCapacity = 1u << 18;

    void Write(const float* data, uint32_t count, bool ring_lapped) {
        if (!armed_.load(std::memory_order_relaxed))
            return;
        busy_.store(true, std::memory_order_seq_cst);
        if (armed_.load(std::memory_order_seq_cst)) {
            if (ring_lapped)
                ring_overflow_.store(true, std::memory_order_relaxed);
            if (!tap_overflow_.load(std::memory_order_relaxed)) {
                const uint32_t free_space = kCapacity - buffer_.Available();
                const uint32_t to_write = count < free_space ? count : free_space;
                if (to_write > 0)
                    buffer_.Write(data, to_write);
                if (to_write < count)
                    tap_overflow_.store(true, std::memory_order_relaxed);
            }
        }
        busy_.store(false, std::memory_order_release);
    }

    // Discards undrained samples, clears both flags, then arms.
    void Arm() {
        Clear();
        armed_.store(true, std::memory_order_seq_cst);
    }

    // On return no producer is inside Write, so nothing more enters until the
    // next Arm. Undrained samples and both flags are kept.
    void Disarm() {
        armed_.store(false, std::memory_order_seq_cst);
        while (busy_.load(std::memory_order_seq_cst))
            std::this_thread::yield();
    }

    // Disarms and discards everything, flags included: destroy's state.
    void Clear() {
        Disarm();
        buffer_.Reset();
        tap_overflow_.store(false, std::memory_order_relaxed);
        ring_overflow_.store(false, std::memory_order_relaxed);
    }

    uint32_t Drain(float* out, uint32_t capacity) { return buffer_.Read(out, capacity); }

    bool Armed() const { return armed_.load(std::memory_order_acquire); }
    bool TapOverflowed() const { return tap_overflow_.load(std::memory_order_acquire); }
    bool RingOverflowed() const { return ring_overflow_.load(std::memory_order_acquire); }

private:
    RingBuffer<float, kCapacity> buffer_;
    std::atomic<bool> armed_{false};
    std::atomic<bool> busy_{false};
    std::atomic<bool> tap_overflow_{false};
    std::atomic<bool> ring_overflow_{false};
};

// The main ring and the tap behind one producer call, so captured and pushed
// audio reach the tap through the same code.
struct TappedRing {
    RingBuffer<float> ring;
    Tap tap;

    void Write(const float* data, uint32_t count) {
        const bool lapped = ring.Write(data, count);
        tap.Write(data, count, lapped);
    }
};

#endif // TAP_H
