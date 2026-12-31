#include "navigation_query.hpp"
#include <cassert>
#include <string>
#include <string_view>
#include <vector>
int main() {
    const auto fields = yunji::sim::navigation_definition();
    std::vector<std::string> stack;
    unsigned departures=0, arrivals=0, legs=0, runways=0, enroute=0, restrictions=0;
    for (std::string_view field : fields) {
        if (field.starts_with("OPEN ")) {
            const auto name=field.substr(5);
            if (name=="DEPARTURE") { assert(stack.back()=="AIRPORT"); ++departures; }
            if (name=="ARRIVAL") { assert(stack.back()=="AIRPORT"); ++arrivals; }
            if (name=="RUNWAY_TRANSITION") { assert(stack.back()=="DEPARTURE" || stack.back()=="ARRIVAL"); ++runways; }
            if (name=="ENROUTE_TRANSITION") { assert(stack.back()=="DEPARTURE" || stack.back()=="ARRIVAL"); ++enroute; }
            if (name=="APPROACH_LEG") ++legs;
            stack.emplace_back(name);
        } else if (field.starts_with("CLOSE ")) {
            assert(!stack.empty() && stack.back()==field.substr(6));
            stack.pop_back();
        } else {
            assert(!stack.empty());
            if (field=="APPROACH_ALT_DESC" || field=="ALTITUDE1" || field=="ALTITUDE2"
                || field=="APPROACH_SPEED_DESC" || field=="SPEED_LIMIT") {
                assert(stack.back()=="APPROACH_LEG"); ++restrictions;
            }
        }
    }
    assert(stack.empty() && departures==1 && arrivals==1 && legs==6 && runways==2 && enroute==2 && restrictions==30);
    const auto basic=yunji::sim::navigation_definition(false);
    assert(fields.size()==basic.size()+30);
    for (std::string_view field:basic)
        assert(field!="APPROACH_ALT_DESC" && field!="ALTITUDE1" && field!="ALTITUDE2"
            && field!="APPROACH_SPEED_DESC" && field!="SPEED_LIMIT");
}
