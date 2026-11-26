// Ghi trạng thái ứng dụng (chuỗi JSON) ra biến window.__moba để smoke test trong trình duyệt không giao diện
// đọc được, không cần chụp màn hình. Chỉ có tác dụng trong bản build web.
mergeInto(LibraryManager.library, {
    MobaReport: function (jsonPointer) {
        try {
            window.__moba = JSON.parse(UTF8ToString(jsonPointer));
        } catch (error) {
            window.__moba = { reportError: String(error) };
        }
    }
});
