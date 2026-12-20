#include "common.h"
#include <eos_sdk.h>
#include <eos_auth.h>
#include <eos_connect.h>
#include <eos_friends.h>
#include <eos_userinfo.h>
#include <eos_lobby.h>

// All callbacks and commands run on the platform tick thread.
static EOS_HPlatform sdk;
static EOS_HAuth auth;
static EOS_HConnect connectApi;
static EOS_HFriends friendsApi;
static EOS_HUserInfo users;
static EOS_HLobby lobby;
static EOS_EpicAccountId account;
static EOS_ProductUserId player;
static string room, key;
static bool leaving;

static bool ok(EOS_EResult result) {
    if (result == EOS_EResult::EOS_Success) return true;
    emit(string("error Epic Games: ") + EOS_EResult_ToString(result));
    return false;
}

static void EOS_CALL createdUser(const EOS_Connect_CreateUserCallbackInfo* r) {
    if (!ok(r->ResultCode)) return;
    player = r->LocalUserId;
    emit("signed");
}
static void EOS_CALL connected(const EOS_Connect_LoginCallbackInfo* r) {
    if (r->ResultCode == EOS_EResult::EOS_InvalidUser) {
        EOS_Connect_CreateUserOptions o{EOS_CONNECT_CREATEUSER_API_LATEST};
        o.ContinuanceToken = r->ContinuanceToken;
        EOS_Connect_CreateUser(connectApi,&o,nullptr,createdUser);
    } else if (ok(r->ResultCode)) {
        player = r->LocalUserId;
        emit("signed");
    }
}
static void EOS_CALL loggedIn(const EOS_Auth_LoginCallbackInfo* r) {
    if (!ok(r->ResultCode)) return;
    account = r->LocalUserId;
    EOS_Auth_CopyIdTokenOptions copy{EOS_AUTH_COPYIDTOKEN_API_LATEST};
    copy.AccountId = account;
    EOS_Auth_IdToken* token = nullptr;
    if (!ok(EOS_Auth_CopyIdToken(auth,&copy,&token))) return;
    EOS_Connect_Credentials credentials{EOS_CONNECT_CREDENTIALS_API_LATEST};
    credentials.Type = EOS_EExternalCredentialType::EOS_ECT_EPIC_ID_TOKEN;
    credentials.Token = token->JsonWebToken;
    EOS_Connect_LoginOptions o{EOS_CONNECT_LOGIN_API_LATEST};
    o.Credentials = &credentials;
    EOS_Connect_Login(connectApi,&o,nullptr,connected);
    EOS_Auth_IdToken_Release(token);
}

static void EOS_CALL profile(const EOS_UserInfo_QueryUserInfoCallbackInfo* r) {
    if (r->ResultCode != EOS_EResult::EOS_Success) return;
    EOS_UserInfo_CopyUserInfoOptions o{EOS_USERINFO_COPYUSERINFO_API_LATEST};
    o.LocalUserId = account;
    o.TargetUserId = r->TargetUserId;
    EOS_UserInfo* info = nullptr;
    if (EOS_UserInfo_CopyUserInfo(users,&o,&info) != EOS_EResult::EOS_Success) return;
    char id[128]; int32_t size = sizeof(id);
    if (EOS_EpicAccountId_ToString(r->TargetUserId,id,&size) == EOS_EResult::EOS_Success)
        emit(string("friend ") + id + " " + (info->DisplayName ? info->DisplayName : id));
    EOS_UserInfo_Release(info);
}
static void EOS_CALL friendsLoaded(const EOS_Friends_QueryFriendsCallbackInfo* r) {
    if (!ok(r->ResultCode)) return;
    EOS_Friends_GetFriendsCountOptions count{EOS_FRIENDS_GETFRIENDSCOUNT_API_LATEST};
    count.LocalUserId = account;
    int total = EOS_Friends_GetFriendsCount(friendsApi,&count);
    for (int i=0; i<total; ++i) {
        EOS_Friends_GetFriendAtIndexOptions f{EOS_FRIENDS_GETFRIENDATINDEX_API_LATEST};
        f.LocalUserId = account;
        f.Index = i;
        EOS_UserInfo_QueryUserInfoOptions o{EOS_USERINFO_QUERYUSERINFO_API_LATEST};
        o.LocalUserId = account;
        o.TargetUserId = EOS_Friends_GetFriendAtIndex(friendsApi,&f);
        EOS_Friends_GetStatusOptions status{EOS_FRIENDS_GETSTATUS_API_LATEST};
        status.LocalUserId = account;
        status.TargetUserId = o.TargetUserId;
        if (EOS_Friends_GetStatus(friendsApi,&status) == EOS_EFriendsStatus::EOS_FS_Friends)
            EOS_UserInfo_QueryUserInfo(users,&o,nullptr,profile);
    }
}
static void EOS_CALL invitesLoaded(const EOS_Lobby_QueryInvitesCallbackInfo* r) {
    if (!ok(r->ResultCode)) return;
    EOS_Lobby_GetInviteCountOptions count{EOS_LOBBY_GETINVITECOUNT_API_LATEST};
    count.LocalUserId = player;
    auto total = EOS_Lobby_GetInviteCount(lobby,&count);
    for (uint32_t i=0; i<total; ++i) {
        EOS_Lobby_GetInviteIdByIndexOptions o{EOS_LOBBY_GETINVITEIDBYINDEX_API_LATEST};
        o.LocalUserId = player;
        o.Index = i;
        char id[1024]; int32_t size = sizeof(id);
        if (EOS_Lobby_GetInviteIdByIndex(lobby,&o,id,&size) == EOS_EResult::EOS_Success)
            emit(string("incoming ") + id + " Epic invitation " + std::to_string(i+1));
    }
}
static void EOS_CALL sent(const EOS_Lobby_SendInviteCallbackInfo* r) {
    emit(r->ResultCode == EOS_EResult::EOS_Success ? "notice Invitation sent." : "notice Invitation failed.");
}
static void EOS_CALL mapped(const EOS_Connect_QueryExternalAccountMappingsCallbackInfo* r) {
    auto id = static_cast<string*>(r->ClientData);
    EOS_Connect_GetExternalAccountMappingsOptions m{EOS_CONNECT_GETEXTERNALACCOUNTMAPPING_API_LATEST};
    m.LocalUserId = player;
    m.AccountIdType = EOS_EExternalAccountType::EOS_EAT_EPIC;
    m.TargetExternalUserId = id->c_str();
    auto target = EOS_Connect_GetExternalAccountMapping(connectApi,&m);
    delete id;
    if (!target || r->ResultCode != EOS_EResult::EOS_Success) {
        emit("notice Friend must sign in to this product first."); return;
    }
    EOS_Lobby_SendInviteOptions o{EOS_LOBBY_SENDINVITE_API_LATEST};
    o.LocalUserId = player;
    o.LobbyId = room.c_str();
    o.TargetUserId = target;
    EOS_Lobby_SendInvite(lobby,&o,nullptr,sent);
}
static void EOS_CALL published(const EOS_Lobby_UpdateLobbyCallbackInfo* r) {
    if (ok(r->ResultCode)) emit("host " + key);
}
static void EOS_CALL created(const EOS_Lobby_CreateLobbyCallbackInfo* r) {
    if (!ok(r->ResultCode)) return;
    room = r->LobbyId;
    EOS_Lobby_UpdateLobbyModificationOptions o{EOS_LOBBY_UPDATELOBBYMODIFICATION_API_LATEST};
    o.LocalUserId = player;
    o.LobbyId = room.c_str();
    EOS_HLobbyModification mod = nullptr;
    if (!ok(EOS_Lobby_UpdateLobbyModification(lobby,&o,&mod))) return;
    // Member attributes are shared with lobby members. Never publish a searchable lobby attribute.
    EOS_Lobby_AttributeData data{EOS_LOBBY_ATTRIBUTEDATA_API_LATEST};
    data.Key = "COOP_V14";
    data.ValueType = EOS_ELobbyAttributeType::EOS_AT_STRING;
    data.Value.AsUtf8 = key.c_str();
    EOS_LobbyModification_AddMemberAttributeOptions add{EOS_LOBBYMODIFICATION_ADDMEMBERATTRIBUTE_API_LATEST};
    add.Attribute = &data;
    add.Visibility = EOS_ELobbyAttributeVisibility::EOS_LAT_PUBLIC;
    if (ok(EOS_LobbyModification_AddMemberAttribute(mod,&add))) {
        EOS_Lobby_UpdateLobbyOptions update{EOS_LOBBY_UPDATELOBBY_API_LATEST};
        update.LobbyModificationHandle = mod;
        EOS_Lobby_UpdateLobby(lobby,&update,nullptr,published);
    }
    EOS_LobbyModification_Release(mod);
}
static void EOS_CALL joined(const EOS_Lobby_JoinLobbyCallbackInfo* r) {
    if (!ok(r->ResultCode)) return;
    room = r->LobbyId;
    EOS_Lobby_CopyLobbyDetailsHandleOptions copy{EOS_LOBBY_COPYLOBBYDETAILSHANDLE_API_LATEST};
    copy.LocalUserId = player;
    copy.LobbyId = room.c_str();
    EOS_HLobbyDetails details = nullptr;
    if (!ok(EOS_Lobby_CopyLobbyDetailsHandle(lobby,&copy,&details))) return;
    EOS_LobbyDetails_GetLobbyOwnerOptions owner{EOS_LOBBYDETAILS_GETLOBBYOWNER_API_LATEST};
    EOS_LobbyDetails_CopyMemberAttributeByKeyOptions get{EOS_LOBBYDETAILS_COPYMEMBERATTRIBUTEBYKEY_API_LATEST};
    get.TargetUserId = EOS_LobbyDetails_GetLobbyOwner(details,&owner);
    get.AttrKey = "COOP_V14";
    EOS_Lobby_Attribute* attr = nullptr;
    if (ok(EOS_LobbyDetails_CopyMemberAttributeByKey(details,&get,&attr))) {
        if (attr->Data->ValueType == EOS_ELobbyAttributeType::EOS_AT_STRING && attr->Data->Value.AsUtf8)
            emit(string("guest ") + attr->Data->Value.AsUtf8);
        else emit("error Incompatible lobby.");
        EOS_Lobby_Attribute_Release(attr);
    }
    EOS_LobbyDetails_Release(details);
}

static void dispatch(const string& cmd) {
    if (cmd == "refresh") {
        EOS_Friends_QueryFriendsOptions f{EOS_FRIENDS_QUERYFRIENDS_API_LATEST};
        f.LocalUserId = account;
        EOS_Friends_QueryFriends(friendsApi,&f,nullptr,friendsLoaded);
        EOS_Lobby_QueryInvitesOptions q{EOS_LOBBY_QUERYINVITES_API_LATEST};
        q.LocalUserId = player;
        EOS_Lobby_QueryInvites(lobby,&q,nullptr,invitesLoaded);
    } else if (cmd.substr(0,7) == "create " && room.empty()) {
        key = cmd.substr(7);
        EOS_Lobby_CreateLobbyOptions o{EOS_LOBBY_CREATELOBBY_API_LATEST};
        o.LocalUserId = player;
        o.MaxLobbyMembers = 4;
        o.PermissionLevel = EOS_ELobbyPermissionLevel::EOS_LPL_INVITEONLY;
        o.bAllowInvites = EOS_TRUE;
        o.bDisableHostMigration = EOS_TRUE;
        o.BucketId = "coop14";
        EOS_Lobby_CreateLobby(lobby,&o,nullptr,created);
    } else if (cmd.substr(0,7) == "invite " && !room.empty()) {
        auto id = new string(cmd.substr(7));
        const char* ids[] = {id->c_str()};
        EOS_Connect_QueryExternalAccountMappingsOptions o{EOS_CONNECT_QUERYEXTERNALACCOUNTMAPPINGS_API_LATEST};
        o.LocalUserId = player;
        o.AccountIdType = EOS_EExternalAccountType::EOS_EAT_EPIC;
        o.ExternalAccountIdCount = 1;
        o.ExternalAccountIds = ids;
        EOS_Connect_QueryExternalAccountMappings(connectApi,&o,id,mapped);
    } else if (cmd.substr(0,5) == "join " && room.empty()) {
        EOS_Lobby_CopyLobbyDetailsHandleByInviteIdOptions copy{EOS_LOBBY_COPYLOBBYDETAILSHANDLEBYINVITEID_API_LATEST};
        copy.InviteId = cmd.c_str()+5;
        EOS_HLobbyDetails details = nullptr;
        if (!ok(EOS_Lobby_CopyLobbyDetailsHandleByInviteId(lobby,&copy,&details))) return;
        EOS_Lobby_JoinLobbyOptions o{EOS_LOBBY_JOINLOBBY_API_LATEST};
        o.LocalUserId = player;
        o.LobbyDetailsHandle = details;
        EOS_Lobby_JoinLobby(lobby,&o,nullptr,joined);
        EOS_LobbyDetails_Release(details);
    }
}
static void EOS_CALL left(const EOS_Lobby_LeaveLobbyCallbackInfo*) { leaving = false; }

int main() {
    auto product = setting("RDR2COOP_EOS_PRODUCT_ID"), sandbox = setting("RDR2COOP_EOS_SANDBOX_ID");
    auto deployment = setting("RDR2COOP_EOS_DEPLOYMENT_ID"), client = setting("RDR2COOP_EOS_CLIENT_ID");
    auto secret = setting("RDR2COOP_EOS_CLIENT_SECRET");
    if (product.empty() || sandbox.empty() || deployment.empty() || client.empty() || secret.empty()) {
        emit("error Missing Epic product and client configuration."); return 1;
    }
    EOS_InitializeOptions init{EOS_INITIALIZE_API_LATEST};
    init.ProductName = "RDR2Coop";
    init.ProductVersion = "1.0";
    if (!ok(EOS_Initialize(&init))) return 1;
    EOS_Platform_Options options{EOS_PLATFORM_OPTIONS_API_LATEST};
    options.ProductId = product.c_str();
    options.SandboxId = sandbox.c_str();
    options.DeploymentId = deployment.c_str();
    options.ClientCredentials.ClientId = client.c_str();
    options.ClientCredentials.ClientSecret = secret.c_str();
    options.Flags = EOS_PF_DISABLE_OVERLAY;
    sdk = EOS_Platform_Create(&options);
    if (!sdk) { emit("error Cannot initialize Epic Games."); EOS_Shutdown(); return 1; }
    auth = EOS_Platform_GetAuthInterface(sdk);
    connectApi = EOS_Platform_GetConnectInterface(sdk);
    users = EOS_Platform_GetUserInfoInterface(sdk);
    friendsApi = EOS_Platform_GetFriendsInterface(sdk);
    lobby = EOS_Platform_GetLobbyInterface(sdk);
    EOS_Auth_Credentials credentials{EOS_AUTH_CREDENTIALS_API_LATEST};
    credentials.Type = EOS_ELoginCredentialType::EOS_LCT_AccountPortal;
    EOS_Auth_LoginOptions login{EOS_AUTH_LOGIN_API_LATEST};
    login.Credentials = &credentials;
    login.ScopeFlags = EOS_EAuthScopeFlags::EOS_AS_BasicProfile | EOS_EAuthScopeFlags::EOS_AS_FriendsList;
    EOS_Auth_Login(auth,&login,nullptr,loggedIn);
    string cmd;
    while (input(cmd)) {
        EOS_Platform_Tick(sdk);
        if (player && !cmd.empty()) dispatch(cmd);
        Sleep(16);
    }
    if (!room.empty()) {
        EOS_Lobby_LeaveLobbyOptions o{EOS_LOBBY_LEAVELOBBY_API_LATEST};
        o.LocalUserId = player;
        o.LobbyId = room.c_str();
        leaving = true;
        EOS_Lobby_LeaveLobby(lobby,&o,nullptr,left);
        for (int i=0; i<40 && leaving; ++i) { EOS_Platform_Tick(sdk); Sleep(16); }
    }
    EOS_Platform_Release(sdk);
    EOS_Shutdown();
}
