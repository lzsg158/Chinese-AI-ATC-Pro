#include "pushback_protocol.hpp"
#include <cassert>
#include <iostream>
#include <string_view>

using namespace yunji::sim::pushback;

int main() {
    const auto start = parse("PUSHBACK 7 3 START\r");
    assert(start && start->id == 7 && start->generation == 3
           && start->action == Action::Start);
    const auto stop = parse("PUSHBACK 8 3 STOP");
    assert(stop && stop->id == 8 && stop->generation == 3
           && stop->action == Action::Stop);
    for (auto bad : {"PUSHBACK", "PUSHBACK 1 1", "PUSHBACK 1 1 START extra",
                     "PUSHBACK  1 1 START", "PUSHBACK 1 1 START ",
                     "PUSHBACK 0 1 START", "PUSHBACK 1 0 START",
                     "PUSHBACK +1 1 START", "PUSHBACK 1 1 start",
                     "PUSHBACK 9007199254740992 1 START",
                     "PUSHBACK 1 18446744073709551616 START",
                     "PUSHBACK 1 1 START\n", "PUSH 1 1 START"})
        assert(!parse(std::string_view{bad}));
    std::cout << "pushback protocol tests passed\n";
}
