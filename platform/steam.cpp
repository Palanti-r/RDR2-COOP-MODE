#include "common.h"
#include <steam/steam_api.h>
#include <map>

struct SteamLobby {
    CSteamID room;
    string key;
    std::map<string,CSteamID> pending;
    CCallResult<SteamLobby,LobbyCreated_t> created;
    CCallResult<SteamLobby,LobbyEnter_t> entered;
    STEAM_CALLBACK(SteamLobby, invited, LobbyInvite_t);
    STEAM_CALLBACK(SteamLobby, requested, GameLobbyJoinRequested_t);
    STEAM_CALLBACK(SteamLobby, member, LobbyChatUpdate_t);
    STEAM_CALLBACK(SteamLobby, message, LobbyChatMsg_t);

    void offer(CSteamID lobby, CSteamID sender) {
        if (!SteamFriends()->HasFriend(sender, k_EFriendFlagImmediate)) return;
        auto id = std::to_string(lobby.ConvertToUint64());
        pending[id] = sender;
        emit("incoming " + id + " " + SteamFriends()->GetFriendPersonaName(sender));
    }
    void onCreate(LobbyCreated_t* data, bool failed) {
        if (failed || data->m_eResult != k_EResultOK) { emit("error Cannot create Steam lobby."); return; }
        room = CSteamID(data->m_ulSteamIDLobby);
        emit("host " + key);
    }
    void onEnter(LobbyEnter_t* data, bool failed) {
        if (failed || data->m_EChatRoomEnterResponse != k_EChatRoomEnterResponseSuccess) {
            emit("error Cannot join Steam lobby."); return;
        }
        room = CSteamID(data->m_ulSteamIDLobby);
        if (SteamMatchmaking()->GetLobbyOwner(room) != pending[std::to_string(room.ConvertToUint64())]) {
            emit("error Steam lobby owner changed."); return;
        }
        // Request the key after joining so an early membership callback cannot lose it.
        SteamMatchmaking()->SendLobbyChatMsg(room, "ready", 5);
    }
    void dispatch(const string& cmd) {
        auto api = SteamMatchmaking();
        if (cmd == "refresh") {
            for (int i=0; i<SteamFriends()->GetFriendCount(k_EFriendFlagImmediate); ++i) {
                auto id = SteamFriends()->GetFriendByIndex(i, k_EFriendFlagImmediate);
                emit("friend " + std::to_string(id.ConvertToUint64()) + " " + SteamFriends()->GetFriendPersonaName(id));
            }
            for (auto& pair : pending)
                emit("incoming " + pair.first + " " + SteamFriends()->GetFriendPersonaName(pair.second));
        } else if (cmd.substr(0,7) == "create " && !room.IsValid()) {
            key = cmd.substr(7);
            created.Set(api->CreateLobby(k_ELobbyTypePrivate, 4), this, &SteamLobby::onCreate);
        } else if (cmd.substr(0,7) == "invite " && room.IsValid()) {
            auto id = CSteamID(std::strtoull(cmd.c_str()+7,nullptr,10));
            emit(api->InviteUserToLobby(room,id) ? "notice Invitation sent." : "notice Invitation failed.");
        } else if (cmd.substr(0,5) == "join " && !room.IsValid() && pending.count(cmd.substr(5))) {
            entered.Set(api->JoinLobby(CSteamID(std::strtoull(cmd.c_str()+5,nullptr,10))), this, &SteamLobby::onEnter);
        }
    }
};

void SteamLobby::invited(LobbyInvite_t* e) {
    if (e->m_ulGameID == SteamUtils()->GetAppID()) offer(CSteamID(e->m_ulSteamIDLobby), CSteamID(e->m_ulSteamIDUser));
}
void SteamLobby::requested(GameLobbyJoinRequested_t* e) { offer(e->m_steamIDLobby, e->m_steamIDFriend); }
void SteamLobby::member(LobbyChatUpdate_t* e) {
    if (room.IsValid() && room.ConvertToUint64() == e->m_ulSteamIDLobby && key.empty() &&
        pending[std::to_string(e->m_ulSteamIDLobby)].ConvertToUint64() == e->m_ulSteamIDUserChanged &&
        e->m_rgfChatMemberStateChange != k_EChatMemberStateChangeEntered) emit("error Host left.");
}
void SteamLobby::message(LobbyChatMsg_t* e) {
    if (!room.IsValid() || room.ConvertToUint64() != e->m_ulSteamIDLobby) return;
    char data[64]{};
    CSteamID sender;
    EChatEntryType type;
    auto api = SteamMatchmaking();
    int n = api->GetLobbyChatEntry(room, e->m_iChatID, &sender, data, sizeof(data), &type);
    if (n <= 0 || n > int(sizeof(data)) || type != k_EChatEntryTypeChat) return;
    if (!key.empty() && string(data,n) == "ready") api->SendLobbyChatMsg(room,key.data(),int(key.size()));
    if (key.empty() && n == 22 && sender == pending[std::to_string(room.ConvertToUint64())])
        emit("guest " + string(data,n));
}

int main() {
    auto app = setting("RDR2COOP_STEAM_APP_ID");
    if (app.empty() || !SteamAPI_Init()) { emit("error Check Steam client and mod App ID."); return 1; }
    if (std::to_string(SteamUtils()->GetAppID()) != app || !SteamUser()->BLoggedOn()) {
        emit("error Sign in to Steam with access to the configured app.");
        SteamAPI_Shutdown(); return 1;
    }
    {
        SteamLobby lobby;
        emit("signed");
        string cmd;
        while (input(cmd)) {
            SteamAPI_RunCallbacks();
            if (!cmd.empty()) lobby.dispatch(cmd);
            Sleep(16);
        }
        if (lobby.room.IsValid()) SteamMatchmaking()->LeaveLobby(lobby.room);
    }
    SteamAPI_Shutdown();
}
