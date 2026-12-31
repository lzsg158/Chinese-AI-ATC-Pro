#include "terrain_query.hpp"
#include <cassert>
using namespace yunji::sim::terrain_query;

int main() {
    const std::string id = "1234567890abcdef1234567890abcdef";
    const std::string frame = std::string(prefix) + id + "|";
    assert(request(id, {"1.25,-2.5", "-90,180"}) == frame + "1.25,-2.5;-90,180");
    assert(!request(id, {}));
    assert(!request(id, {"91,0"}));
    assert(!request(id, {"0,181"}));
    assert(!request(id, {"nan,0"}));
    assert(!request(id, {"0,0;" }));
    assert(!request(id, std::vector<std::string_view>(21, "0,0")));
    assert(!request("bad", {"0,0"}));
    auto elevations = response(frame + "-10.5,0,1234.25", id, 3);
    assert(elevations && (*elevations)[0] == -10.5 && (*elevations)[2] == 1234.25);
    assert(!response(frame + "1,2", id, 1));
    assert(!response(frame + "1", id, 2));
    assert(!response(frame + "1,", id, 2));
    assert(!response(frame + "nan", id, 1));
    assert(!response(frame + "12001", id, 1));
    assert(!response(frame + "1", "00000000000000000000000000000000", 1));
    assert(!response(frame + "1", id, 0));
}
