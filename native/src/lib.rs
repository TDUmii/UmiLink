//! One bounded native call per PC, irrespective of the number of viewers.
//! No process, path, interface name or network address crosses this ABI.
use core::{mem, ptr};
use windows_sys::Win32::{
    Foundation::FILETIME,
    NetworkManagement::{
        IpHelper::{
            FreeMibTable, GetIfTable2, IF_TYPE_SOFTWARE_LOOPBACK, IF_TYPE_TUNNEL, MIB_IF_TABLE2,
        },
        Ndis::IfOperStatusUp,
    },
    Storage::FileSystem::GetDiskFreeSpaceExW,
    System::{
        Power::{GetSystemPowerStatus, SYSTEM_POWER_STATUS},
        SystemInformation::{
            GetTickCount64, GetWindowsDirectoryW, GlobalMemoryStatusEx, MEMORYSTATUSEX,
        },
        Threading::GetSystemTimes,
    },
};

#[repr(C)]
#[derive(Default)]
pub struct Snapshot {
    ticks: u64,
    idle: u64,
    kernel: u64,
    user: u64,
    memory: u64,
    available: u64,
    drive: u64,
    free: u64,
    received: u64,
    sent: u64,
    // Locally compare the set of adapters before subtracting counters.
    generation: u64,
    battery: i32,
    mains: i32,
}

#[derive(Default)]
struct Network {
    rx: u64,
    tx: u64,
    generation: u64,
}

impl Network {
    fn add(&mut self, id: u64, rx: u64, tx: u64) {
        self.rx = self.rx.saturating_add(rx);
        self.tx = self.tx.saturating_add(tx);
        self.generation ^= id.wrapping_mul(0x9e3779b97f4a7c15).rotate_left(17);
    }
}

fn network() -> Network {
    let mut hardware = Network::default();
    let mut virtuals = Network::default();
    let mut table: *mut MIB_IF_TABLE2 = ptr::null_mut();
    // SAFETY: GetIfTable2 owns the allocation until FreeMibTable. Its trailing
    // array contains NumEntries initialized rows, not just the first element
    // of the flexible array in the C header. No references escape this scope.
    unsafe {
        if GetIfTable2(&mut table) != 0 || table.is_null() {
            return hardware;
        }
        let count = (*table).NumEntries as usize;
        let start = ptr::addr_of!((*table).Table)
            .cast::<windows_sys::Win32::NetworkManagement::IpHelper::MIB_IF_ROW2>();
        for index in 0..count {
            let row = &*start.add(index);
            if row.OperStatus != IfOperStatusUp
                || matches!(row.Type, IF_TYPE_TUNNEL | IF_TYPE_SOFTWARE_LOOPBACK)
            {
                continue;
            }
            // Prefer hardware counters to avoid counting the VPN twice.
            let target = if row.InterfaceAndOperStatusFlags._bitfield & 1 != 0 {
                &mut hardware
            } else {
                &mut virtuals
            };
            target.add(row.InterfaceLuid.Value, row.InOctets, row.OutOctets);
        }
        FreeMibTable(table.cast());
    }
    if hardware.generation != 0 {
        hardware
    } else {
        virtuals
    }
}

fn timer(t: FILETIME) -> u64 {
    (u64::from(t.dwHighDateTime) << 32) | u64::from(t.dwLowDateTime)
}

fn read() -> Snapshot {
    let mut snapshot = Snapshot {
        battery: -1,
        mains: -1,
        ..Default::default()
    };
    // SAFETY: All Win32 outputs are pointer-free C records with valid zero
    // representations. The path comes exclusively from the OS. Read the
    // system volume, never an arbitrary or disconnected working directory.
    unsafe {
        let mut idle: FILETIME = mem::zeroed();
        let mut kernel: FILETIME = mem::zeroed();
        let mut user: FILETIME = mem::zeroed();
        snapshot.ticks = GetTickCount64();
        if GetSystemTimes(&mut idle, &mut kernel, &mut user) != 0 {
            snapshot.idle = timer(idle);
            snapshot.kernel = timer(kernel);
            snapshot.user = timer(user);
        }
        let mut ram: MEMORYSTATUSEX = mem::zeroed();
        ram.dwLength = mem::size_of::<MEMORYSTATUSEX>() as u32;
        if GlobalMemoryStatusEx(&mut ram) != 0 {
            snapshot.memory = ram.ullTotalPhys;
            snapshot.available = ram.ullAvailPhys;
        }
        let mut path = [0u16; 261];
        let n = GetWindowsDirectoryW(path.as_mut_ptr(), path.len() as u32) as usize;
        if n >= 3 && n < path.len() && path[1] == b':' as u16 && path[2] == b'\\' as u16 {
            path[3] = 0;
            let mut free = 0;
            let mut total = 0;
            if GetDiskFreeSpaceExW(path.as_ptr(), &mut free, &mut total, ptr::null_mut()) != 0 {
                snapshot.drive = total;
                snapshot.free = free;
            }
        }
        let mut power: SYSTEM_POWER_STATUS = mem::zeroed();
        if GetSystemPowerStatus(&mut power) != 0 {
            if power.BatteryFlag & 128 == 0 && power.BatteryLifePercent <= 100 {
                snapshot.battery = power.BatteryLifePercent.into();
            }
            if power.ACLineStatus <= 1 {
                snapshot.mains = power.ACLineStatus.into();
            }
        }
    }
    let net = network();
    snapshot.received = net.rx;
    snapshot.sent = net.tx;
    snapshot.generation = net.generation;
    snapshot
}

/// # Safety
/// The caller must own a writable, aligned buffer of exactly the given size.
/// The size is checked before writing and the pointer is never retained.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn umi_sample_v1(out: *mut Snapshot, bytes: u32) -> i32 {
    if bytes as usize != mem::size_of::<Snapshot>() || out.is_null() || !out.is_aligned() {
        return 0;
    }
    // SAFETY: The caller supplies one correctly sized output, as above.
    unsafe { out.write(read()) };
    1
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn abi_fails_closed() {
        assert_eq!(mem::size_of::<Snapshot>(), 96);
        let mut snap = Snapshot::default();
        // SAFETY: Invalid size / null must be rejected before writing.
        unsafe {
            assert_eq!(umi_sample_v1(ptr::null_mut(), 96), 0);
            assert_eq!(umi_sample_v1(&mut snap, 88), 0);
            assert_eq!(snap.ticks, 0);
            assert_eq!(umi_sample_v1(&mut snap, 96), 1);
        }
        assert!(snap.kernel >= snap.idle && snap.kernel > 0);
        assert!(snap.memory >= snap.available && snap.memory > 0);
        assert!(snap.drive >= snap.free && snap.drive > 0);
        assert!((-1..=100).contains(&snap.battery));
    }

    #[test]
    fn adapter_order_does_not_look_like_a_reconnect() {
        let mut a = Network::default();
        let mut b = Network::default();
        a.add(17, 300, 1);
        a.add(34, 400, 2);
        b.add(34, 400, 2);
        assert_ne!(a.generation, b.generation);
        b.add(17, 300, 1);
        assert_eq!(a.generation, b.generation);
        assert_eq!((a.rx, a.tx), (700, 3));
        a.add(45, u64::MAX, 1);
        assert_eq!(a.rx, u64::MAX);
    }
}
